using IacAgent.Core;

namespace IacAgent.Host.Recording;

/// <summary>
/// What a run saw of tool calling. Read from the run itself, not from the model's name: a list of
/// "known good" models is a model name in code, and it would say "confirmed" for a run whose model
/// called nothing. A model that ignores its tools must read as a missing capability, not as a worse
/// architecture, and only the run can tell.
/// </summary>
internal static class FunctionCalling
{
    /// <summary>The arm had no tools, so the run says nothing about the model.</summary>
    public const string Off = "off";

    /// <summary>At least one tool call reached the host.</summary>
    public const string Used = "used";

    /// <summary>Tools were offered and the model called none. Not proof it cannot, but the row cannot be read as a tools result.</summary>
    public const string Unused = "unused";

    public static string Label(ToolPolicy tools, int calls)
    {
        if (tools.Limits.Count == 0)
        {
            return Off;
        }

        return calls > 0 ? Used : Unused;
    }
}
