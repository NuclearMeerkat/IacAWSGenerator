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

    private static AITool? Create(IAgentTools tools, string tool)
    {
        return tool switch
        {
            ToolPolicy.Names.Validate => AIFunctionFactory.Create(
                async (CancellationToken cancellationToken) => (await tools.ValidateAsync(cancellationToken).ConfigureAwait(false)).Text,
                ToolPolicy.Names.Validate,
                "Format, initialise and validate the Terraform you have written. Returns the errors, or says it is valid."),

            ToolPolicy.Names.ResourceSchema => AIFunctionFactory.Create(
                async (string resourceType, string? attribute, CancellationToken cancellationToken) =>
                    (await tools.ResourceSchemaAsync(resourceType, attribute, cancellationToken).ConfigureAwait(false)).Text,
                ToolPolicy.Names.ResourceSchema,
                "Report whether an AWS resource type supports an argument at the provider version this project pins."),

            ToolPolicy.Names.ScanSecurity => AIFunctionFactory.Create(
                async (CancellationToken cancellationToken) => (await tools.ScanSecurityAsync(cancellationToken).ConfigureAwait(false)).Text,
                ToolPolicy.Names.ScanSecurity,
                "Scan the Terraform you have written for misconfiguration. Advisory only."),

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
