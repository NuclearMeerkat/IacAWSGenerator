using Microsoft.Extensions.AI;

namespace IacAgent.Plugins.Agents;

/// <summary>Decode time is the stream after the first reasoning or content chunk. The wait before that chunk is excluded.</summary>
internal static class ChatTiming
{
    public static bool IsToken(ChatResponseUpdate update)
    {
        if (!string.IsNullOrEmpty(update.Text))
        {
            return true;
        }

        foreach (var content in update.Contents)
        {
            if (content is TextReasoningContent reasoning
                && (!string.IsNullOrEmpty(reasoning.Text) || !string.IsNullOrEmpty(reasoning.ProtectedData)))
            {
                return true;
            }
        }

        return false;
    }

    public static long DecodeMs(long? firstTokenMs, long endMs)
    {
        return firstTokenMs is null ? 0 : Math.Max(0, endMs - firstTokenMs.Value);
    }
}
