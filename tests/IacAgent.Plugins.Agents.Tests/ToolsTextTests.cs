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

        Assert.DoesNotContain("check(files)", client.LastSystem!, StringComparison.Ordinal);
        Assert.DoesNotContain("tools below", client.LastSystem, StringComparison.OrdinalIgnoreCase);
        Assert.Null(client.LastOptions?.Tools);
    }

    [Fact]
    public async Task RunAsync_WithTools_AttachesOnlyTheGrantedOnes()
    {
        var client = new ScriptedChatClient(Files);
        using var scope = AgentTestHost.Open(client);
        var developer = scope.Profile("trio").Agents.Single(agent => agent.Role == AgentRole.Developer);
        var tools = new FakeTools(ToolPolicy.Default.Only(ToolPolicy.Names.Check, ToolPolicy.Names.ResourceSchema));

        await developer.RunAsync(new AgentContext("hello", true, Tools: tools), CancellationToken.None);

        var names = client.LastOptions!.Tools!.Select(tool => tool.Name).ToList();
        Assert.Equal([ToolPolicy.Names.Check, ToolPolicy.Names.ResourceSchema], names);
    }

    /// <summary>
    /// The stated limit is rendered from the policy in force. A number typed into a prompt file would
    /// drift from the number the host applies, which is the defect KnownGates exists to prevent.
    /// </summary>
    [Fact]
    public void Preamble_StatesTheLimitThatIsActuallyEnforced()
    {
        var policy = new ToolPolicy([new ToolLimit(ToolPolicy.Names.Check, 7)], MaxTotalMs: 1000);

        var text = ToolsText.Preamble(new FakeTools(policy));

        Assert.Contains("Limit 7.", text, StringComparison.Ordinal);
        Assert.DoesNotContain("Limit 2.", text, StringComparison.Ordinal);
    }

    /// <summary>
    /// One check before answering costs under a minute and saves a whole repair iteration, so it is
    /// the one call that must not be discouraged. A blanket "use these sparingly" would suppress it.
    /// </summary>
    [Fact]
    public void Preamble_AsksForCheckEveryTimeAndForTheOthersOnlyWhenNeeded()
    {
        var text = ToolsText.Preamble(new FakeTools(ToolPolicy.Default));

        Assert.Contains("run once before you answer, every time", text, StringComparison.Ordinal);
        Assert.Contains("when you are unsure", text, StringComparison.Ordinal);
        Assert.Contains("only when you need information your input does not contain", text, StringComparison.Ordinal);
    }

    /// <summary>
    /// In the pilot a developer with tools returned no files JSON in 6 of 23 attempts and one without
    /// tools in 0 of 22. Passing the draft to a checker must not read as handing it in.
    /// </summary>
    [Fact]
    public void Preamble_WithCheck_SaysCheckSubmitsNothingAndTheAnswerMustHoldEveryFile()
    {
        var text = ToolsText.Preamble(new FakeTools(ToolPolicy.Default));

        Assert.Contains("check submits nothing", text, StringComparison.Ordinal);
        Assert.Contains("must contain every file you return, including the ones you passed to check", text, StringComparison.Ordinal);
        Assert.Contains("what accepts your work", text, StringComparison.Ordinal);
        Assert.Contains("teaches you nothing", text, StringComparison.Ordinal);
    }

    /// <summary>A reviewer writes no files, so it is never told how to finish a draft.</summary>
    [Fact]
    public void Preamble_WithoutCheck_SaysNothingAboutDraftsOrSubmitting()
    {
        var text = ToolsText.Preamble(new FakeTools(ToolPolicy.Default.Only(ToolPolicy.Names.ResourceSchema, ToolPolicy.Names.ReadProjectFile)));

        Assert.DoesNotContain("check", text, StringComparison.Ordinal);
        Assert.DoesNotContain("How to finish", text, StringComparison.Ordinal);
        Assert.Contains("changes nothing and submits nothing", text, StringComparison.Ordinal);
    }

    /// <summary>
    /// The draft exists only in the model's reply, so the checker sees it only if the model can pass
    /// it. In the 9 December pilot validate took no arguments and checked the previous attempt instead.
    /// </summary>
    [Fact]
    public async Task For_Check_PassesTheModelsDraftToTheToolbox()
    {
        const string name = ToolPolicy.Names.Check;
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
    public async Task For_CheckWithoutFiles_PassesAnEmptyDraft()
    {
        var tools = new FakeTools(ToolPolicy.Default);
        var function = ToolFunctions.For(tools)!.OfType<AIFunction>().Single(tool => tool.Name == ToolPolicy.Names.Check);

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

        public IReadOnlyList<ToolCallRecord> Log { get; } = [];

        public IReadOnlyList<string> Available => policy.Limits.Select(limit => limit.Tool).ToList();

        public ToolPolicy Policy => policy;

        public IReadOnlyList<GeneratedFile>? LastDraft { get; private set; }

        public Task<ToolResult> CheckAsync(IReadOnlyList<GeneratedFile> draft, CancellationToken cancellationToken)
        {
            LastDraft = draft;
            return Task.FromResult(new ToolResult("passes", true));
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
