namespace IacAgent.Host.Init;

/// <summary>One thing about the project that will matter later, found without running anything.</summary>
/// <param name="Kind">A short tag, so the console can order and colour the list.</param>
/// <param name="Message">What was found, in one sentence.</param>
public sealed record ProjectNote(string Kind, string Message);

/// <summary>
/// What <c>init</c> found. It describes; it changes no Terraform and contacts no backend, and the
/// console says so, because the name sits uncomfortably close to <c>terraform init</c>, which does
/// the opposite.
/// </summary>
/// <param name="Directory">The directory that was read.</param>
/// <param name="Project">The configuration found, or null for an empty directory.</param>
/// <param name="Candidates">
/// Every directory holding Terraform under the target. More than one is the case that has to be
/// asked about rather than guessed.
/// </param>
/// <param name="Notes">Project-level findings. <c>doctor</c> checks the machine; this checks the project.</param>
/// <param name="Written">Where <c>.iacagent</c> was written, or null when nothing was written.</param>
/// <param name="Cancelled">True when the user was asked which root module to use and did not choose.</param>
public sealed record InitReport(
    string Directory,
    TerraformProjectSummary? Project,
    IReadOnlyList<string> Candidates,
    IReadOnlyList<ProjectNote> Notes,
    string? Written,
    bool Cancelled = false);

/// <summary>The part of the configuration worth showing a person.</summary>
public sealed record TerraformProjectSummary(
    string Directory,
    int FileCount,
    int ResourceCount,
    IReadOnlyDictionary<string, int> ResourceTypes,
    int VariableCount,
    int OutputCount,
    int DataSourceCount,
    IReadOnlyList<string> Modules,
    string? AwsProviderVersion,
    string? RequiredVersion,
    string? Backend);
