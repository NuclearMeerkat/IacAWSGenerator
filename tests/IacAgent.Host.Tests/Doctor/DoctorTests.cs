using System.Net.Http;

using IacAgent.Core;
using IacAgent.Host.Doctor;

using Microsoft.Extensions.AI;

namespace IacAgent.Host.Tests.Doctor;

public sealed class DoctorTests
{
    [Fact]
    public async Task CheckAsync_MissingTerraform_IncludesFixAndFails()
    {
        var doctor = new IacAgent.Host.Doctor.Doctor(
            new FakeProcessRunner(fileName => throw new InvalidOperationException($"'{fileName}' was not found on PATH.")),
            new ThrowingHttpClientFactory(),
            new ProbeRouter(Calls));

        var report = await doctor.CheckAsync(new DoctorRequest(true, null), CancellationToken.None);

        Assert.False(report.Succeeded);
        var terraform = Assert.Single(report.Checks, check => check.Name == "terraform");
        Assert.False(terraform.Passed);
        Assert.Contains("PATH", terraform.Fix, StringComparison.Ordinal);
    }

    [Fact]
    public async Task CheckAsync_InfracostMissing_DoesNotFailWhenRequiredToolsExist()
    {
        var doctor = new IacAgent.Host.Doctor.Doctor(new FakeProcessRunner(RunTools), new ThrowingHttpClientFactory(), new ProbeRouter(Calls));

        var report = await doctor.CheckAsync(new DoctorRequest(true, null), CancellationToken.None);

        Assert.True(report.Succeeded);
        var infracost = Assert.Single(report.Checks, check => check.Name == "infracost");
        Assert.False(infracost.Passed);
        Assert.False(infracost.Required);
        var trivy = Assert.Single(report.Checks, check => check.Name == "trivy");
        Assert.False(trivy.Passed);
        Assert.False(trivy.Required);
    }

    [Fact]
    public async Task CheckAsync_MissingApiKeyWithoutEndpoint_Fails()
    {
        var doctor = new IacAgent.Host.Doctor.Doctor(new FakeProcessRunner(RunTools), new ThrowingHttpClientFactory(), new ProbeRouter(Calls));

        var report = await doctor.CheckAsync(new DoctorRequest(false, null), CancellationToken.None);

        Assert.False(report.Succeeded);
        var model = Assert.Single(report.Checks, check => check.Name == "model");
        Assert.Contains("OPENROUTER_API_KEY", model.Fix, StringComparison.Ordinal);
        Assert.Contains("--endpoint", model.Fix, StringComparison.Ordinal);
    }

    [Fact]
    public async Task CheckAsync_OpenRouterMode_DoesNotContactEndpoint()
    {
        var doctor = new IacAgent.Host.Doctor.Doctor(new FakeProcessRunner(RunTools), new ThrowingHttpClientFactory(), new ProbeRouter(Calls));

        var report = await doctor.CheckAsync(new DoctorRequest(true, "  "), CancellationToken.None);

        Assert.True(report.Succeeded);
        Assert.Contains(report.Checks, check => check.Name == "model" && check.Passed);
    }

    [Fact]
    public async Task CheckAsync_ModelCallsTheTool_PassesFunctionCalling()
    {
        var report = await Probe(Calls);

        var check = Assert.Single(report.Checks, check => check.Name == FunctionCallingProbe.CheckName);
        Assert.True(check.Passed);
        Assert.False(check.Required);
    }

    /// <summary>A model that answers in text must be flagged, and must not fail doctor: it is advisory.</summary>
    [Fact]
    public async Task CheckAsync_ModelAnswersInText_FlagsFunctionCallingWithoutFailing()
    {
        var report = await Probe(() => new ChatResponse(new ChatMessage(ChatRole.Assistant, "Status: ok")));

        Assert.True(report.Succeeded);
        var check = Assert.Single(report.Checks, check => check.Name == FunctionCallingProbe.CheckName);
        Assert.False(check.Passed);
        Assert.Contains("unused", check.Detail, StringComparison.Ordinal);
    }

    [Fact]
    public async Task CheckAsync_ProviderRejectsTools_ReportsTheFailureWithoutFailing()
    {
        // The shape the OpenAI client produces for OpenRouter's refusal, as seen on perplexity/sonar.
        var report = await Probe(() => throw new InvalidOperationException("HTTP 404 (: )\n\nNo endpoints found that support tool use.\nstack-like detail"));

        Assert.True(report.Succeeded);
        var check = Assert.Single(report.Checks, check => check.Name == FunctionCallingProbe.CheckName);
        Assert.False(check.Passed);
        Assert.Equal("The probe call failed: HTTP 404 (: ) No endpoints found that support tool use.", check.Detail);
    }

    /// <summary>The probe is a paid call. Without a usable model it is skipped, not attempted.</summary>
    [Fact]
    public async Task CheckAsync_NoApiKey_MakesNoProbeCall()
    {
        var router = new ProbeRouter(() => throw new InvalidOperationException("must not be called"));
        var doctor = new IacAgent.Host.Doctor.Doctor(new FakeProcessRunner(RunTools), new ThrowingHttpClientFactory(), router);

        var report = await doctor.CheckAsync(new DoctorRequest(false, null), CancellationToken.None);

        Assert.DoesNotContain(report.Checks, check => check.Name == FunctionCallingProbe.CheckName);
        Assert.Equal(0, router.Calls);
    }

    [Fact]
    public async Task CheckAsync_Probe_DeclaresTheToolAndCapsTheReply()
    {
        var router = new ProbeRouter(Calls);
        var doctor = new IacAgent.Host.Doctor.Doctor(new FakeProcessRunner(RunTools), new ThrowingHttpClientFactory(), router);

        await doctor.CheckAsync(new DoctorRequest(true, null), CancellationToken.None);

        var options = Assert.IsType<ChatOptions>(router.LastOptions);
        Assert.Equal("report_status", Assert.Single(options.Tools!).Name);
        Assert.Equal(1024, options.MaxOutputTokens);
    }

    private static ChatResponse Calls()
    {
        return new ChatResponse(new ChatMessage(ChatRole.Assistant, [new FunctionCallContent("call-1", "report_status")]));
    }

    private static Task<DoctorReport> Probe(Func<ChatResponse> reply)
    {
        var doctor = new IacAgent.Host.Doctor.Doctor(new FakeProcessRunner(RunTools), new ThrowingHttpClientFactory(), new ProbeRouter(reply));
        return doctor.CheckAsync(new DoctorRequest(true, null), CancellationToken.None);
    }

    private static ProcessResult RunTools(string fileName)
    {
        if (fileName is "infracost" or "trivy")
        {
            throw new InvalidOperationException($"'{fileName}' was not found on PATH.");
        }

        return new ProcessResult(0, fileName + " 1.0", string.Empty);
    }

    private sealed class FakeProcessRunner(Func<string, ProcessResult> run) : IProcessRunner
    {
        public Task<ProcessResult> RunAsync(
            string fileName,
            IReadOnlyList<string> arguments,
            string workingDirectory,
            CancellationToken cancellationToken)
        {
            return Task.FromResult(run(fileName));
        }
    }

    private sealed class ThrowingHttpClientFactory : IHttpClientFactory
    {
        public HttpClient CreateClient(string name)
        {
            throw new InvalidOperationException("The doctor contacted a model endpoint.");
        }
    }

    private sealed class ProbeRouter(Func<ChatResponse> reply) : IModelRouter, IChatClient
    {
        public int Calls { get; private set; }

        public ChatOptions? LastOptions { get; private set; }

        public IChatClient GetClient(ModelTier tier) => this;

        public string GetModelId(ModelTier tier) => "test-model";

        public ChatOptions CreateChatOptions() => new() { MaxOutputTokens = 65536 };

        public decimal? EstimateCostUsd(string modelId, int inputTokens, int outputTokens) => null;

        public Task<ChatResponse> GetResponseAsync(IEnumerable<ChatMessage> messages, ChatOptions? options = null, CancellationToken cancellationToken = default)
        {
            Calls++;
            LastOptions = options;
            return Task.FromResult(reply());
        }

        public IAsyncEnumerable<ChatResponseUpdate> GetStreamingResponseAsync(IEnumerable<ChatMessage> messages, ChatOptions? options = null, CancellationToken cancellationToken = default)
        {
            throw new NotSupportedException();
        }

        public object? GetService(Type serviceType, object? serviceKey = null) => null;

        public void Dispose()
        {
        }
    }
}
