using System.Text.Json;

using IacAgent.Core;
using IacAgent.Host.Configuration;
using IacAgent.Host.Recording;
using IacAgent.Host.Redaction;

namespace IacAgent.Host.Tests.Recording;

/// <summary>
/// The tool log and the developer's failure reach run.json, redacted, and leave no trace on a run
/// that had neither: a control arm has to record exactly what it recorded before.
/// </summary>
public sealed class RunRecorderToolLogTests : IDisposable
{
    private const string Secret = "sk-or-v1-0123456789abcdef0123456789abcdef0123456789abcdef0123456789abcdef";
    private readonly string _directory = Directory.CreateTempSubdirectory("iacagent-recorder-").FullName;

    public void Dispose()
    {
        Directory.Delete(_directory, recursive: true);
    }

    [Fact]
    public async Task WriteAsync_ToolLogAndFailure_AreWrittenAndRedacted()
    {
        var recorder = Recorder();
        recorder.RecordIteration(new IterationRecord(
            1,
            [new GateSummary(KnownGates.Developer, false, 1, 1)],
            new TokenCount(10, 5),
            new Dictionary<string, int> { [ToolPolicy.Names.Check] = 1 },
            100,
            [new ToolCallRecord(ToolPolicy.Names.Check, "main.tf (10 chars)", "key = " + Secret, true)],
            "The developer did not return a files JSON object. Its reply began: \"" + Secret + "\""));

        var iteration = await IterationAsync(recorder);

        var call = iteration.GetProperty("toolLog")[0];
        Assert.Equal("check", call.GetProperty("tool").GetString());
        Assert.Equal("main.tf (10 chars)", call.GetProperty("input").GetString());
        Assert.True(call.GetProperty("ran").GetBoolean());
        Assert.DoesNotContain(Secret, call.GetProperty("answer").GetString(), StringComparison.Ordinal);
        Assert.DoesNotContain(Secret, iteration.GetProperty("developerFailure").GetString(), StringComparison.Ordinal);
        Assert.Contains("did not return a files JSON object", iteration.GetProperty("developerFailure").GetString(), StringComparison.Ordinal);
    }

    [Fact]
    public async Task WriteAsync_NoToolsAndNoFailure_WritesNeitherField()
    {
        var recorder = Recorder();
        recorder.RecordIteration(new IterationRecord(1, [new GateSummary(KnownGates.Validate, true, 0, 0)], new TokenCount(10, 5)));

        var iteration = await IterationAsync(recorder);

        Assert.False(iteration.TryGetProperty("toolLog", out _));
        Assert.False(iteration.TryGetProperty("developerFailure", out _));
    }

    private RunRecorder Recorder()
    {
        var request = new GenerateRequest("hello", "full", _directory, "test-model", null, null, 1, null, true);
        return new RunRecorder(request, [new OpenRouterKeyRedactionRule()], "strong", "cheap", "baseline");
    }

    private async Task<JsonElement> IterationAsync(RunRecorder recorder)
    {
        await recorder.WriteAsync(_directory, RunOutcome.GateFailed, CancellationToken.None);
        using var document = JsonDocument.Parse(await File.ReadAllTextAsync(Path.Combine(_directory, "run.json")));
        return document.RootElement.GetProperty("iterations")[0].Clone();
    }
}
