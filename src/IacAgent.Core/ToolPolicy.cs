namespace IacAgent.Core;

/// <summary>How many times one tool may be called in a single iteration.</summary>
public sealed record ToolLimit(string Tool, int MaxCalls);

/// <summary>
/// What an agent is allowed to do with tools during one iteration. The host enforces every number
/// here; none of it is a sentence in a prompt, because a limit the model can ignore is not a limit.
/// </summary>
/// <param name="Limits">Per-tool call ceilings. A tool absent from the list cannot be called at all.</param>
/// <param name="MaxTotalMs">
/// Wall-clock ceiling for all tool work in one iteration. Needed independently of the call counts:
/// Infracost reached its 180-second timeout in seven of eight invocations on 7 December, so two
/// permitted calls is already six minutes.
/// </param>
public sealed record ToolPolicy(IReadOnlyList<ToolLimit> Limits, int MaxTotalMs)
{
    /// <summary>Known tool names, so a limit and a call site cannot drift apart.</summary>
    public static class Names
    {
        /// <summary>Validates the current draft.</summary>
        public const string Validate = "validate";

        /// <summary>Reports whether a resource supports an argument at the pinned provider version.</summary>
        public const string ResourceSchema = "resource_schema";

        /// <summary>Scans the current draft for misconfiguration.</summary>
        public const string ScanSecurity = "scan_security";

        /// <summary>Reads one file that existed before the run.</summary>
        public const string ReadProjectFile = "read_project_file";

        /// <summary>Prices the current draft at the declared load.</summary>
        public const string EstimateCost = "estimate_cost";
    }

    /// <summary>No tools at all. This is the control arm, and it reaches the model as a null toolbox.</summary>
    public static ToolPolicy Off { get; } = new([], 0);

    /// <summary>
    /// The default ceilings. Small on purpose: a tool is for checking work before submitting it, not
    /// for searching. Two validates is draft-then-confirm; a third would be a loop.
    /// </summary>
    public static ToolPolicy Default { get; } = new(
        [
            new ToolLimit(Names.Validate, 2),
            new ToolLimit(Names.ResourceSchema, 8),
            new ToolLimit(Names.ScanSecurity, 1),
            new ToolLimit(Names.ReadProjectFile, 5),
            new ToolLimit(Names.EstimateCost, 1),
        ],
        MaxTotalMs: 120_000);

    /// <summary>Gets a value indicating whether any tool is available.</summary>
    public bool Enabled => Limits.Count > 0;

    /// <summary>Returns the ceiling for one tool, or zero when it is not granted.</summary>
    public int MaxCalls(string tool)
    {
        ArgumentNullException.ThrowIfNull(tool);
        foreach (var limit in Limits)
        {
            if (string.Equals(limit.Tool, tool, StringComparison.Ordinal))
            {
                return limit.MaxCalls;
            }
        }

        return 0;
    }

    /// <summary>Returns this policy with only the named tools kept, for a role that gets a subset.</summary>
    public ToolPolicy Only(params string[] tools)
    {
        ArgumentNullException.ThrowIfNull(tools);
        return new ToolPolicy(Limits.Where(limit => tools.Contains(limit.Tool, StringComparer.Ordinal)).ToList(), MaxTotalMs);
    }
}
