using System.ComponentModel;

using IacAgent.Core;

using Microsoft.Extensions.AI;

namespace IacAgent.Plugins.Agents;

/// <summary>
/// Turns a toolbox into the functions a model can call.
/// </summary>
/// <remarks>
/// Every function closes over the toolbox, which already knows the workspace, so none of them takes a
/// path or a command from the model. <c>read_project_file</c> takes a name, and the host checks it
/// against the files that existed before the run — so the worst a model can ask for is a file of this
/// project's own, and anything else comes back as a sentence saying so.
/// </remarks>
internal static class ToolFunctions
{
    /// <summary>Builds the callable functions for one agent, or null when it has no tools.</summary>
    public static IList<AITool>? For(IAgentTools? tools)
    {
        if (tools is null || tools.Available.Count == 0)
        {
            return null;
        }

        var functions = new List<AITool>();
        foreach (var tool in tools.Available)
        {
            var function = Create(tools, tool);
            if (function is not null)
            {
                functions.Add(function);
            }
        }

        return functions.Count == 0 ? null : functions;
    }

    /// <summary>
    /// The draft lives only in the model's reply until it answers, so a checker can see it only if it
    /// is passed. Files left out are checked as they stand, which is how the host merges an answer.
    /// </summary>
    private const string FilesDescription =
        "Every file you have written or changed this turn, each as {\"path\",\"content\"}, with the full content. Files you leave out are checked as they stand from the last attempt.";

    private static AITool? Create(IAgentTools tools, string tool)
    {
        return tool switch
        {
            ToolPolicy.Names.Validate => AIFunctionFactory.Create(
                async ([Description(FilesDescription)] DraftFile[]? files = null, CancellationToken cancellationToken = default) =>
                    (await tools.ValidateAsync(DraftFile.ToGenerated(files), cancellationToken).ConfigureAwait(false)).Text,
                ToolPolicy.Names.Validate,
                "Format, initialise and validate your draft. Returns the errors, or says it is valid."),

            ToolPolicy.Names.ResourceSchema => AIFunctionFactory.Create(
                async (string resourceType, string? attribute, CancellationToken cancellationToken) =>
                    (await tools.ResourceSchemaAsync(resourceType, attribute, cancellationToken).ConfigureAwait(false)).Text,
                ToolPolicy.Names.ResourceSchema,
                "Report whether an AWS resource type supports an argument at the provider version this project pins."),

            ToolPolicy.Names.ScanSecurity => AIFunctionFactory.Create(
                async ([Description(FilesDescription)] DraftFile[]? files = null, CancellationToken cancellationToken = default) =>
                    (await tools.ScanSecurityAsync(DraftFile.ToGenerated(files), cancellationToken).ConfigureAwait(false)).Text,
                ToolPolicy.Names.ScanSecurity,
                "Scan your draft for misconfiguration. Advisory only."),

            ToolPolicy.Names.ReadProjectFile => AIFunctionFactory.Create(
                async (string path, CancellationToken cancellationToken) =>
                    (await tools.ReadProjectFileAsync(path, cancellationToken).ConfigureAwait(false)).Text,
                ToolPolicy.Names.ReadProjectFile,
                "Read one Terraform file that existed in this project before this run started."),

            ToolPolicy.Names.EstimateCost => AIFunctionFactory.Create(
                async (CancellationToken cancellationToken) => (await tools.EstimateCostAsync(cancellationToken).ConfigureAwait(false)).Text,
                ToolPolicy.Names.EstimateCost,
                "Estimate the monthly cost of the Terraform you have written."),

            _ => null,
        };
    }
}
