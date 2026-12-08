using IacAgent.Core;
using IacAgent.Host.Pipeline;
using IacAgent.Host.Terraform;

namespace IacAgent.Host.Init;

/// <summary>
/// Prepares a directory for the tool: reads the Terraform already there, asks the project-level
/// questions once, and writes <c>.iacagent/</c>. It changes no Terraform and contacts no backend.
/// </summary>
/// <remarks>
/// Deliberately free of a model and of the service container, so it runs with no API key and in
/// milliseconds. The whole point is to separate understanding existing infrastructure from changing
/// it, which only works if understanding is cheap enough to do before deciding anything.
/// </remarks>
public sealed class InitCommand(IUserInteraction interaction, IEnumerable<IRedactionRule> rules)
{
    private readonly IReadOnlyList<IRedactionRule> _rules = rules.ToList();

    /// <summary>Reads <paramref name="directory"/> and writes what it found.</summary>
    /// <param name="directory">The directory to prepare.</param>
    /// <param name="reset">True to discard the declared state as well as the derived state.</param>
    /// <param name="autoApprove">True to choose the first root module instead of asking.</param>
    /// <param name="cancellationToken">Cancellation.</param>
    public async Task<InitReport> RunAsync(
        string directory,
        bool reset,
        bool autoApprove,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(directory);
        var root = Path.GetFullPath(directory);
        var candidates = ConfigurationReader.FindConfigurations(root);
        var chosen = await ChooseAsync(root, candidates, autoApprove, cancellationToken).ConfigureAwait(false);
        if (chosen is null && candidates.Count > 1)
        {
            return new InitReport(root, null, candidates, [], null, Cancelled: true);
        }

        var project = chosen is null ? null : ConfigurationReader.Read(chosen);
        var store = ContextStore.For(root, _rules);
        await store.WriteProjectAsync(Document(root, project, chosen), reset, cancellationToken).ConfigureAwait(false);
        return new InitReport(root, Summarise(project), candidates, Notes(project), store.Root);
    }

    /// <summary>
    /// Picks the root module. One is no question at all; several is the case that must be asked
    /// about, because writing into the wrong environment is not a recoverable mistake.
    /// </summary>
    private async Task<string?> ChooseAsync(
        string root,
        IReadOnlyList<string> candidates,
        bool autoApprove,
        CancellationToken cancellationToken)
    {
        if (candidates.Count == 0)
        {
            return null;
        }

        if (candidates.Count == 1)
        {
            return candidates[0];
        }

        if (autoApprove)
        {
            return candidates[0];
        }

        var listed = candidates.Select((path, index) => $"  {index + 1}. {Relative(root, path)}");
        var question = string.Join(
            Environment.NewLine,
            ["This path holds more than one Terraform project:", .. listed, string.Empty, "Which one? Enter a number."]);
        var answer = await interaction.AskAsync(question, cancellationToken).ConfigureAwait(false);
        return int.TryParse(answer, out var pick) && pick >= 1 && pick <= candidates.Count
            ? candidates[pick - 1]
            : null;
    }

    private static ProjectDocument Document(string root, TerraformProject? project, string? chosen)
    {
        if (project is null)
        {
            return new ProjectDocument { RootModule = "." };
        }

        return new ProjectDocument
        {
            RootModule = chosen is null ? "." : Relative(root, chosen),
            Files = project.Files,
            Resources = project.ResourceAddresses,
            DataSources = project.DataSources,
            Variables = project.Variables,
            Outputs = project.Outputs,
            Modules = project.Modules.Select(module => new ProjectModuleDocument(module.Name, module.Source, module.Version)).ToList(),
            RequiredVersion = project.RequiredVersion,
            AwsProviderVersion = project.AwsProviderVersion,
            Backend = project.Backend,
            HasState = project.HasState,
            Initialised = project.Initialised,
            Hash = ConfigurationHash.Of(project.Directory, project.Files),
        };
    }

    private static TerraformProjectSummary? Summarise(TerraformProject? project)
    {
        return project is null
            ? null
            : new TerraformProjectSummary(
                project.Directory,
                project.Files.Count,
                project.ResourceBlockCount,
                project.ResourceTypes,
                project.Variables.Count,
                project.Outputs.Count,
                project.DataSources.Count,
                project.Modules.Select(module => module.Version is null ? module.Source : $"{module.Source}  {module.Version}").ToList(),
                project.AwsProviderVersion,
                project.RequiredVersion,
                project.Backend);
    }

    /// <summary>
    /// The project-level checks. <c>doctor</c> asks whether the machine can run the tool; these ask
    /// whether the project will cooperate, so the answer arrives now rather than as a confusing
    /// failure three iterations into a generate.
    /// </summary>
    private static IReadOnlyList<ProjectNote> Notes(TerraformProject? project)
    {
        if (project is null)
        {
            return [];
        }

        var notes = new List<ProjectNote>();
        if (project.Backend is not null)
        {
            notes.Add(new ProjectNote("backend", $"State is held in a {project.Backend} backend. It was not contacted."));
        }

        if (project.AwsProviderVersion is not null)
        {
            notes.Add(new ProjectNote("provider", $"The AWS provider is pinned at {project.AwsProviderVersion}. Anything added has to work within it."));
        }

        if (project.AwsProviderVersion is null && project.ResourceCount > 0)
        {
            notes.Add(new ProjectNote("provider", "No AWS provider version is pinned, so a later terraform init may pick a different one."));
        }

        foreach (var module in project.Modules)
        {
            notes.Add(new ProjectNote("module", $"Module {module.Name} comes from {module.Source}. Its internals will not be edited."));
        }

        if (!project.Initialised && project.ResourceCount > 0)
        {
            notes.Add(new ProjectNote("init", "This directory has never been initialised by Terraform."));
        }

        if (project.HasState)
        {
            notes.Add(new ProjectNote("state", "A local state file is present, so a change can be checked for destroys."));
        }

        return notes;
    }

    private static string Relative(string root, string path)
    {
        var relative = Path.GetRelativePath(root, path);
        return relative == "." ? "." : relative.Replace('\\', '/');
    }
}
