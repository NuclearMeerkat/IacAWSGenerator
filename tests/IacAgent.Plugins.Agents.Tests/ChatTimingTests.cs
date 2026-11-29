using Microsoft.Extensions.AI;

namespace IacAgent.Plugins.Agents.Tests;

public sealed class ChatTimingTests
{
    [Fact]
    public void IsToken_ReasoningChunk_StartsTheClock()
    {
        var update = new ChatResponseUpdate(ChatRole.Assistant, [new TextReasoningContent("think")]);

        Assert.True(ChatTiming.IsToken(update));
    }

    [Fact]
    public void IsToken_EmptyUpdate_DoesNotStartTheClock()
    {
        Assert.False(ChatTiming.IsToken(new ChatResponseUpdate()));
    }

    [Fact]
    public void DecodeMs_ExcludesTheWaitBeforeTheFirstToken()
    {
        Assert.Equal(30, ChatTiming.DecodeMs(50, 80));
        Assert.Equal(0, ChatTiming.DecodeMs(null, 80));
    }
}
