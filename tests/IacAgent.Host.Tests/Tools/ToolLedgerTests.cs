using IacAgent.Core;
using IacAgent.Host.Tools;

namespace IacAgent.Host.Tests.Tools;

/// <summary>
/// The budget is the whole safety story for tools, so it is tested on its own rather than only
/// through a toolbox. Every limit is enforced here, in the host, because a limit a model can ignore
/// is not a limit.
/// </summary>
public sealed class ToolLedgerTests
{
    private const string Tool = ToolPolicy.Names.Validate;

    [Fact]
    public async Task RunAsync_WithinTheLimit_RunsTheWork()
    {
        var runs = 0;
        var ledger = Ledger(Policy(2), () => "state-1");

        var result = await ledger.RunAsync(Tool, string.Empty, _ => Count(ref runs), CancellationToken.None);

        Assert.True(result.Ran);
        Assert.Equal("ran 1", result.Text);
        Assert.Equal(1, ledger.Calls[Tool]);
    }

    [Fact]
    public async Task RunAsync_ToolNotGranted_RefusesWithoutRunning()
    {
        var runs = 0;
        var ledger = Ledger(ToolPolicy.Off, () => "state-1");

        var result = await ledger.RunAsync(Tool, string.Empty, _ => Count(ref runs), CancellationToken.None);

        Assert.False(result.Ran);
        Assert.Equal(0, runs);
        Assert.Contains("not available to you", result.Text, StringComparison.Ordinal);
    }

    /// <summary>
    /// The anti-loop device. Asking the same question about unchanged files cannot produce a new
    /// answer, so the cached one comes back saying so — no process run, no wall clock, and nothing
    /// learned by trying again.
    /// </summary>
    [Fact]
    public async Task RunAsync_SameCallAndUnchangedFiles_AnswersFromTheLastCall()
    {
        var runs = 0;
        var ledger = Ledger(Policy(5), () => "state-1");
        await ledger.RunAsync(Tool, string.Empty, _ => Count(ref runs), CancellationToken.None);

        var second = await ledger.RunAsync(Tool, string.Empty, _ => Count(ref runs), CancellationToken.None);

        Assert.Equal(1, runs);
        Assert.False(second.Ran);
        Assert.StartsWith("ran 1", second.Text, StringComparison.Ordinal);
        Assert.Contains("Unchanged since you last asked", second.Text, StringComparison.Ordinal);
    }

    /// <summary>A repeat that costs no call is also a repeat that cannot exhaust the budget.</summary>
    [Fact]
    public async Task RunAsync_SuppressedRepeat_DoesNotSpendTheBudget()
    {
        var runs = 0;
        var state = "state-1";
        var ledger = Ledger(Policy(2), () => state);
        await ledger.RunAsync(Tool, string.Empty, _ => Count(ref runs), CancellationToken.None);
        await ledger.RunAsync(Tool, string.Empty, _ => Count(ref runs), CancellationToken.None);
        await ledger.RunAsync(Tool, string.Empty, _ => Count(ref runs), CancellationToken.None);

        state = "state-2";
        var afterEdit = await ledger.RunAsync(Tool, string.Empty, _ => Count(ref runs), CancellationToken.None);

        Assert.True(afterEdit.Ran);
        Assert.Equal(2, runs);
    }

    [Fact]
    public async Task RunAsync_FilesChanged_RunsAgain()
    {
        var runs = 0;
        var state = "state-1";
        var ledger = Ledger(Policy(5), () => state);
        await ledger.RunAsync(Tool, string.Empty, _ => Count(ref runs), CancellationToken.None);

        state = "state-2";
        var second = await ledger.RunAsync(Tool, string.Empty, _ => Count(ref runs), CancellationToken.None);

        Assert.True(second.Ran);
        Assert.Equal(2, runs);
    }

    [Fact]
    public async Task RunAsync_DifferentArguments_AreDifferentQuestions()
    {
        var runs = 0;
        var ledger = Ledger(Policy(5), () => "state-1");
        await ledger.RunAsync(Tool, "aws_s3_bucket", _ => Count(ref runs), CancellationToken.None);

        var second = await ledger.RunAsync(Tool, "aws_sqs_queue", _ => Count(ref runs), CancellationToken.None);

        Assert.True(second.Ran);
        Assert.Equal(2, runs);
    }

    /// <summary>
    /// Over the ceiling the agent is told to submit, not handed an error. A model told plainly to
    /// stop stops; an exception would end the run.
    /// </summary>
    [Fact]
    public async Task RunAsync_OverTheLimit_TellsTheAgentToSubmit()
    {
        var runs = 0;
        var state = 0;
        var ledger = Ledger(Policy(2), () => (state++).ToString(System.Globalization.CultureInfo.InvariantCulture));
        await ledger.RunAsync(Tool, string.Empty, _ => Count(ref runs), CancellationToken.None);
        await ledger.RunAsync(Tool, string.Empty, _ => Count(ref runs), CancellationToken.None);

        var third = await ledger.RunAsync(Tool, string.Empty, _ => Count(ref runs), CancellationToken.None);

        Assert.Equal(2, runs);
        Assert.False(third.Ran);
        Assert.Contains("No validate calls left", third.Text, StringComparison.Ordinal);
        Assert.Contains("the gates will check it", third.Text, StringComparison.Ordinal);
    }

    /// <summary>
    /// The time ceiling is separate from the call count on purpose: Infracost reached its
    /// 180-second timeout seven times in eight on 7 December, so two permitted calls is six minutes.
    /// </summary>
    [Fact]
    public async Task RunAsync_TimeBudgetSpent_RefusesEvenWithCallsLeft()
    {
        var state = 0;
        var ledger = Ledger(
            new ToolPolicy([new ToolLimit(Tool, 5)], MaxTotalMs: 1),
            () => (state++).ToString(System.Globalization.CultureInfo.InvariantCulture));
        await ledger.RunAsync(Tool, string.Empty, async _ => { await Task.Delay(20).ConfigureAwait(false); return "slow"; }, CancellationToken.None);

        var second = await ledger.RunAsync(Tool, string.Empty, _ => Task.FromResult("fast"), CancellationToken.None);

        Assert.False(second.Ran);
        Assert.Contains("tool time budget", second.Text, StringComparison.Ordinal);
        Assert.True(ledger.ElapsedMs >= 1);
    }

    [Fact]
    public async Task RunAsync_Throws_DoesNotStopTheClockFromBeingAccounted()
    {
        var ledger = Ledger(Policy(2), () => "state-1");

        await Assert.ThrowsAsync<InvalidOperationException>(() => ledger.RunAsync(
            Tool,
            string.Empty,
            _ => throw new InvalidOperationException("checkov exploded"),
            CancellationToken.None));

        Assert.Equal(1, ledger.Calls[Tool]);
    }

    private static ToolPolicy Policy(int maxCalls)
    {
        return new ToolPolicy([new ToolLimit(Tool, maxCalls)], MaxTotalMs: 60_000);
    }

    private static ToolLedger Ledger(ToolPolicy policy, Func<string> fingerprint)
    {
        return new ToolLedger(policy, fingerprint);
    }

    private static Task<string> Count(ref int runs)
    {
        runs++;
        return Task.FromResult("ran " + runs.ToString(System.Globalization.CultureInfo.InvariantCulture));
    }
}
