using System.Text.Json;

using IacAgent.Core;

using Microsoft.Extensions.AI;

namespace IacAgent.Plugins.Agents.Tests;

/// <summary>
/// The host enforces what happens when a limit is reached; it cannot make a model call a tool at the
/// right moment, which is what this text is for. The two halves must not overlap and must not
/// disagree.
/// </summary>
public sealed class ToolsTextTests
{
    private const string Files = """{"files":[{"path":"main.tf","content":"ok\n"}]}""";

    /// <summary>
    /// The control arm has to be identical to the behaviour before tools existed, so a run with no
    /// toolbox must carry no sentence about tools anywhere — a model told about a tool it cannot call
    /// is not a control.
    /// </summary>
    [Fact]
    public async Task RunAsync_NoTools_SaysNothingAboutToolsAndAttachesNone()
    {
        var client = new ScriptedChatClient(Files);
        using var scope = AgentTestHost.Open(client);
        var developer = scope.Profile("trio").Agents.Single(agent => agent.Role == AgentRole.Developer);

        await developer.RunAsync(new AgentContext("hello", true), CancellationToken.None);

        Assert.DoesNotContain("validate()", client.LastSystem!, StringComparison.Ordinal);
        Assert.DoesNotContain("checkers", client.LastSystem, StringComparison.OrdinalIgnoreCase);
        Assert.Null(client.LastOptions?.Tools);
    }

    [Fact]
    public async Task RunAsync_WithTools_AttachesOnlyTheGrantedOnes()
    {
        var client = new ScriptedChatClient(Files);
        using var scope = AgentTestHost.Open(client);
        var developer = scope.Profile("trio").Agents.Single(agent => agent.Role == AgentRole.Developer);
        var tools = new FakeTools(ToolPolicy.Default.Only(ToolPolicy.Names.Validate, ToolPolicy.Names.ResourceSchema));

        await developer.RunAsync(new AgentContext("hello", true, Tools: tools), CancellationToken.None);

        var names = client.LastOptions!.Tools!.Select(tool => tool.Name).ToList();
        Assert.Equal([ToolPolicy.Names.Validate, ToolPolicy.Names.ResourceSchema], names);
    }

    /// <summary>
    /// The stated limit is rendered from the policy in force. A number typed into a prompt file would
    /// drift from the number the host applies, which is the defect KnownGates exists to prevent.
    /// </summary>
    [Fact]
    public void Preamble_StatesTheLimitThatIsActuallyEnforced()
    {
        var policy = new ToolPolicy([new ToolLimit(ToolPolicy.Names.Validate, 7)], MaxTotalMs: 1000);

        var text = ToolsText.Preamble(new FakeTools(policy));

        Assert.Contains("Limit 7.", text, StringComparison.Ordinal);
        Assert.DoesNotContain("Limit 2.", text, StringComparison.Ordinal);
    }

    /// <summary>
    /// One validate before answering costs seconds and saves a whole repair iteration, so it is the
    /// one call that must not be discouraged. A blanket "use these sparingly" would suppress it.
    /// </summary>
    [Fact]
    public void Preamble_AsksForValidateEveryTimeAndForTheOthersOnlyWhenNeeded()
    {
        var text = ToolsText.Preamble(new FakeTools(ToolPolicy.Default));

        Assert.Contains("run this once before you answer, every time", text, StringComparison.Ordinal);
        Assert.Contains("when you are unsure", text, StringComparison.Ordinal);
        Assert.Contains("once if you wrote or changed something security relevant", text, StringComparison.Ordinal);
    }

    [Fact]
    public void Preamble_SaysTheGatesStillDecideAndThatRepeatingIsPointless()
    {
        var text = ToolsText.Preamble(new FakeTools(ToolPolicy.Default));

        Assert.Contains("they decide nothing", text, StringComparison.Ordinal);
        Assert.Contains("what accepts your work", text, StringComparison.Ordinal);
        Assert.Contains("teaches you nothing", text, StringComparison.Ordinal);
        Assert.Contains("Write the whole configuration first", text, StringComparison.Ordinal);
    }

    /// <summary>
    /// The draft exists only in the model's reply, so the checker sees it only if the model can pass
    /// it. In the 9 December pilot validate took no arguments and checked the previous attempt instead.
    /// </summary>
    [Theory]
    [InlineData(ToolPolicy.Names.Validate)]
    [InlineData(ToolPolicy.Names.ScanSecurity)]
    public async Task For_CheckingTool_PassesTheModelsDraftToTheToolbox(string name)
    {
        var tools = new FakeTools(ToolPolicy.Default);
        var function = ToolFunctions.For(tools)!.OfType<AIFunction>().Single(tool => tool.Name == name);
        using var arguments = JsonDocument.Parse("""{"files":[{"path":"main.tf","content":"resource \"x\" \"y\" {}"},{"path":"handler.py","content":"def handler(e, c): pass"}]}""");

        await function.InvokeAsync(new AIFunctionArguments(arguments.RootElement.EnumerateObject().ToDictionary(p => p.Name, p => (object?)p.Value)));

        Assert.Equal(["main.tf", "handler.py"], tools.LastDraft!.Select(file => file.RelativePath));
        Assert.Equal("def handler(e, c): pass", tools.LastDraft![1].Content);
        Assert.Contains("\"files\"", function.JsonSchema.GetRawText(), StringComparison.Ordinal);
        Assert.Contains("\"path\"", function.JsonSchema.GetRawText(), StringComparison.Ordinal);
    }

    [Fact]
    public async Task For_ValidateWithoutFiles_PassesAnEmptyDraft()
    {
        var tools = new FakeTools(ToolPolicy.Default);
        var function = ToolFunctions.For(tools)!.OfType<AIFunction>().Single(tool => tool.Name == ToolPolicy.Names.Validate);

        await function.InvokeAsync(new AIFunctionArguments());

        Assert.Empty(tools.LastDraft!);
    }

    [Fact]
    public void Preamble_NoTools_IsEmpty()
    {
        Assert.Equal(string.Empty, ToolsText.Preamble(null));
        Assert.Equal(string.Empty, ToolsText.Preamble(new FakeTools(ToolPolicy.Off)));
    }

    private sealed class FakeTools(ToolPolicy policy) : IAgentTools
    {
        public IReadOnlyDictionary<string, int> Calls { get; } = new Dictionary<string, int>(StringComparer.Ordinal);

        public long ElapsedMs => 0;

        public IReadOnlyList<string> Available => policy.Limits.Select(limit => limit.Tool).ToList();

        public ToolPolicy Policy => policy;

        public IReadOnlyList<GeneratedFile>? LastDraft { get; private set; }

        public Task<ToolResult> ValidateAsync(IReadOnlyList<GeneratedFile> draft, CancellationToken cancellationToken)
        {
            LastDraft = draft;
            return Task.FromResult(new ToolResult("valid", true));
        }

        public Task<ToolResult> ScanSecurityAsync(IReadOnlyList<GeneratedFile> draft, CancellationToken cancellationToken)
        {
            LastDraft = draft;
            return Task.FromResult(new ToolResult("clean", true));
        }

        public Task<ToolResult> EstimateCostAsync(CancellationToken cancellationToken)
        {
            return Task.FromResult(new ToolResult("$0", true));
        }

        public Task<ToolResult> ResourceSchemaAsync(string resourceType, string? attribute, CancellationToken cancellationToken)
        {
            return Task.FromResult(new ToolResult("supported", true));
        }

        public Task<ToolResult> ReadProjectFileAsync(string relativePath, CancellationToken cancellationToken)
        {
            return Task.FromResult(new ToolResult("contents", true));
        }
    }
}
