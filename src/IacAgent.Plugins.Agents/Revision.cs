namespace IacAgent.Plugins.Agents;

/// <summary>
/// How a reviewer asks for one more developer pass, and how the developer recognises one. The reviewer
/// writes it and the developer message reads it, so the word lives in one place.
/// </summary>
internal static class Revision
{
    public const string Prefix = "REVISE:";

    public static bool IsRequested(string? text)
    {
        return text is not null && text.TrimStart().StartsWith(Prefix, StringComparison.Ordinal);
    }
}
