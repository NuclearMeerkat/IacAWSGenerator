using IacAgent.Core;
using IacAgent.Host.Pipeline;

namespace IacAgent.Host.Tests.Pipeline;

public sealed class ContextStoreTests
{
    [Fact]
    public async Task WriteAsync_Requirements_LandsInContextAndIsReadable()
    {
        await InDirectory(async directory =>
        {
            var store = ContextStore.For(directory, []);

            await store.WriteAsync("run-1", """{"summary":"upload inbox"}""", [], CancellationToken.None);

            var path = Path.Combine(directory, ".iacagent", "context", "requirements.json");
            Assert.Equal("""{"summary":"upload inbox"}""", await File.ReadAllTextAsync(path));
            Assert.True(File.Exists(Path.Combine(directory, ".iacagent", "README.md")));
        });
    }

    /// <summary>
    /// The log is the reason the tool does not re-ask on the next run, so a second run has to add to
    /// it rather than replace it.
    /// </summary>
    [Fact]
    public async Task WriteAsync_TwoRuns_AppendsBothUnderTheirRunIds()
    {
        await InDirectory(async directory =>
        {
            var store = ContextStore.For(directory, []);

            await store.WriteAsync("run-1", null, ["region is eu-central-1"], CancellationToken.None);
            await store.WriteAsync("run-2", null, ["retention is 14 days"], CancellationToken.None);

            var log = await File.ReadAllTextAsync(Path.Combine(directory, ".iacagent", "context", "decisions.md"));
            Assert.Contains("## run-1", log, StringComparison.Ordinal);
            Assert.Contains("- region is eu-central-1", log, StringComparison.Ordinal);
            Assert.Contains("## run-2", log, StringComparison.Ordinal);
            Assert.Contains("- retention is 14 days", log, StringComparison.Ordinal);
        });
    }

    /// <summary>
    /// <c>.iacagent/</c> may be committed, and <c>Redactor</c> only covers what travels to a model,
    /// so anything persisted from a model reply is redacted on the way to disk as well.
    /// </summary>
    [Fact]
    public async Task WriteAsync_AssumptionHoldsASecret_RedactsItOnDisk()
    {
        await InDirectory(async directory =>
        {
            const string secret = "AKIAIOSFODNN7EXAMPLE";
            var store = ContextStore.For(directory, [new MaskRule(secret)]);

            await store.WriteAsync("run-1", $$"""{"key":"{{secret}}"}""", [$"used {secret}"], CancellationToken.None);

            var context = Path.Combine(directory, ".iacagent", "context");
            Assert.DoesNotContain(secret, await File.ReadAllTextAsync(Path.Combine(context, "decisions.md")), StringComparison.Ordinal);
            Assert.DoesNotContain(secret, await File.ReadAllTextAsync(Path.Combine(context, "requirements.json")), StringComparison.Ordinal);
        });
    }

    [Fact]
    public async Task WriteAsync_NothingToRecord_WritesNoDecisionLog()
    {
        await InDirectory(async directory =>
        {
            var store = ContextStore.For(directory, []);

            await store.WriteAsync("run-1", null, [], CancellationToken.None);

            Assert.False(File.Exists(Path.Combine(directory, ".iacagent", "context", "decisions.md")));
        });
    }

    private static async Task InDirectory(Func<string, Task> test)
    {
        var directory = Directory.CreateTempSubdirectory("iacagent-").FullName;
        try
        {
            await test(directory);
        }
        finally
        {
            Directory.Delete(directory, recursive: true);
        }
    }

    private sealed class MaskRule(string secret) : IRedactionRule
    {
        public string Redact(string text)
        {
            return text.Replace(secret, "[redacted]", StringComparison.Ordinal);
        }
    }
}
