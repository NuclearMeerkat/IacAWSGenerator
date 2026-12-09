namespace IacAgent.Host.Doctor;

/// <summary>
/// Whether tool calls have been seen to work on a model. Confirmed only for
/// <c>openai/gpt-4.1-mini</c>. A model that ignores tools must not be read as a worse architecture.
/// </summary>
internal static class FunctionCalling
{
    public static bool IsConfirmed(string? modelId)
    {
        return modelId is not null && modelId.Contains("gpt-4.1-mini", StringComparison.OrdinalIgnoreCase);
    }

    public static string Label(string? modelId)
    {
        return IsConfirmed(modelId) ? "confirmed" : "unconfirmed";
    }
}
