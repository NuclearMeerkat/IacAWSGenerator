using IacAgent.Core;

namespace IacAgent.Plugins.Agents.Tests.Trio;

public sealed class OrchestratorAgentTests
{
    private const string Asking = """{"assumptions":["region is eu-central-1"],"questions":["Which region?"],"needsHuman":false,"requirements":{"summary":"offset"}}""";

    private const string Revised = """{"assumptions":["page numbers"],"questions":[],"advice":"","needsHuman":false,"requirements":{"summary":"page-number"}}""";

    /// <summary>
    /// The reply schema in the prompt used to show a real region, <c>eu-central-1</c>, as the example
    /// value. The prompt is in context on every call, including the single auto-approve call a
    /// benchmark makes, so a concrete default there competes with the region the task asks for.
    /// </summary>
    [Fact]
    public async Task RunAsync_SystemPrompt_ShowsNoConcreteRegionInTheReplySchema()
    {
        var client = new ScriptedChatClient(Asking);
        await RunAsync(client, new ScriptedInteraction(), autoApprove: true);

        Assert.Contains("\"region\"", client.LastSystem!, StringComparison.Ordinal);
        Assert.DoesNotContain("eu-central-1", client.LastSystem, StringComparison.Ordinal);
        Assert.DoesNotContain("eu-west-1", client.LastSystem, StringComparison.Ordinal);
    }

    /// <summary>The cost scan reads requirements.usage. Without it in the schema every run priced at "small".</summary>
    [Fact]
    public async Task RunAsync_SystemPrompt_AsksForAUsageTier()
    {
        var client = new ScriptedChatClient(Asking);
        await RunAsync(client, new ScriptedInteraction(), autoApprove: true);

        Assert.Contains("\"usage\":", client.LastSystem, StringComparison.Ordinal);
        Assert.Contains("`internal`", client.LastSystem, StringComparison.Ordinal);
        Assert.Contains("`busy`", client.LastSystem, StringComparison.Ordinal);
    }

    [Fact]
    public async Task RunAsync_AutoApprove_MakesOneCallAndAsksNothing()
    {
        var interaction = new ScriptedInteraction("page number");
        var client = new ScriptedChatClient(Asking);
        var result = await RunAsync(client, interaction, autoApprove: true);

        Assert.Equal(1, client.Calls);
        Assert.Empty(interaction.Questions);
        Assert.Contains(result.Assumptions, assumption => assumption == "Assumed a default for: Which region?");
        Assert.Contains("offset", result.RequirementsJson, StringComparison.Ordinal);
    }

    [Fact]
    public async Task RunAsync_ScopeOut_DeclinesWithTheSentenceAndDoesNotFail()
    {
        var client = new ScriptedChatClient("""{"assumptions":[],"questions":[],"scope":"out","decline":"This tool writes AWS infrastructure; a sorting algorithm is application code.","requirements":{}}""");

        var result = await RunAsync(client, new ScriptedInteraction(), autoApprove: true);

        Assert.True(result.Declined);
        Assert.False(result.Failed);
        Assert.Equal("This tool writes AWS infrastructure; a sorting algorithm is application code.", result.FailureMessage);
        Assert.Null(result.RequirementsJson);
    }

    [Fact]
    public async Task RunAsync_ScopeIn_IsNotDeclined()
    {
        var client = new ScriptedChatClient("""{"assumptions":[],"questions":[],"scope":"in","requirements":{"summary":"bucket"}}""");

        var result = await RunAsync(client, new ScriptedInteraction(), autoApprove: true);

        Assert.False(result.Declined);
    }

    private const string Undecided = """{"assumptions":["region is eu-central-1"],"questions":["Which database engine?"],"needsHuman":true,"requirements":{"summary":"choose a database"}}""";

    [Fact]
    public async Task RunAsync_AutoApproveNeedsHumanTwice_StopsForAPerson()
    {
        var interaction = new ScriptedInteraction();
        var client = new ScriptedChatClient(Undecided, Undecided);
        var result = await RunAsync(client, interaction, autoApprove: true);

        Assert.Empty(interaction.Questions);
        Assert.Equal(2, client.Calls);
        Assert.True(result.NeedsHuman);
    }

    /// <summary>
    /// In auto mode nobody can answer, so a decision left for a person goes back to the orchestrator
    /// once, saying plainly that it is now its own, and naming the decision it flagged.
    /// </summary>
    [Fact]
    public async Task RunAsync_AutoApproveNeedsHuman_TellsTheOrchestratorToDecide()
    {
        var interaction = new ScriptedInteraction();
        var client = new ScriptedChatClient(
            Undecided,
            """{"assumptions":["region is eu-central-1","DynamoDB, because the request stores small records."],"questions":[],"needsHuman":false,"requirements":{"summary":"dynamodb"}}""");
        var result = await RunAsync(client, interaction, autoApprove: true);

        Assert.Empty(interaction.Questions);
        Assert.Contains("Decide yourself: true", client.Users[1], StringComparison.Ordinal);
        Assert.Contains("Which database engine?", client.Users[1], StringComparison.Ordinal);
        Assert.False(result.NeedsHuman);
        Assert.Contains("dynamodb", result.RequirementsJson, StringComparison.Ordinal);
        Assert.Contains("Decided without a person: DynamoDB, because the request stores small records.", result.Assumptions);
        Assert.Contains("region is eu-central-1", result.Assumptions);
    }

    /// <summary>
    /// The label is added by code, only to what the decide call added. When the prompt suggested the
    /// phrase, the model put it on ordinary review decisions and the record could not tell them apart.
    /// </summary>
    [Fact]
    public async Task RunAsync_SystemPrompt_DoesNotSuggestTheDecidedLabel()
    {
        var client = new ScriptedChatClient(Revised);
        await RunAsync(client, new ScriptedInteraction(), autoApprove: true);

        Assert.DoesNotContain("Decided without a person", client.LastSystem!, StringComparison.Ordinal);
    }

    [Fact]
    public async Task RunAsync_NoDecideCall_LabelsNothing()
    {
        var client = new ScriptedChatClient(Revised);
        var result = await RunAsync(client, new ScriptedInteraction(), autoApprove: true);

        Assert.DoesNotContain(result.Assumptions, assumption => assumption.Contains("Decided without a person", StringComparison.Ordinal));
    }

    [Fact]
    public async Task RunAsync_SystemPrompt_SaysWhatDecideYourselfMeans()
    {
        var client = new ScriptedChatClient(Revised);
        await RunAsync(client, new ScriptedInteraction(), autoApprove: true);

        Assert.Contains("`Decide yourself: true`", client.LastSystem!, StringComparison.Ordinal);
        Assert.Contains("The decision is yours to make now.", client.LastSystem, StringComparison.Ordinal);
    }

    [Fact]
    public async Task RunAsync_InteractiveNeedsHuman_DoesNotTellTheOrchestratorToDecide()
    {
        var client = new ScriptedChatClient("""{"assumptions":[],"questions":[],"needsHuman":true,"requirements":{"summary":"x"}}""");
        await RunAsync(client, new ScriptedInteraction(), autoApprove: false);

        Assert.Equal(1, client.Calls);
    }

    [Fact]
    public async Task RunAsync_UserAnswers_SecondCallContainsQuestionAndAnswer()
    {
        var interaction = new ScriptedInteraction("page number");
        var client = new ScriptedChatClient(Asking, Revised);
        var result = await RunAsync(client, interaction, autoApprove: false);

        Assert.Contains("Which region?", client.Users[1], StringComparison.Ordinal);
        Assert.Contains("page number", client.Users[1], StringComparison.Ordinal);
        Assert.Contains("page-number", result.RequirementsJson, StringComparison.Ordinal);
        Assert.Contains(result.Assumptions, assumption => assumption == "User was asked \"Which region?\" and answered \"page number\".");
    }

    [Fact]
    public async Task RunAsync_AllAnswersEmpty_MakesNoFollowUpCall()
    {
        var interaction = new ScriptedInteraction(string.Empty);
        var client = new ScriptedChatClient(Asking, Revised);
        var result = await RunAsync(client, interaction, autoApprove: false);

        Assert.Equal(1, client.Calls);
        Assert.Contains("offset", result.RequirementsJson, StringComparison.Ordinal);
        Assert.Contains(result.Assumptions, assumption => assumption == "User was asked \"Which region?\" and answered \"\".");
    }

    [Fact]
    public async Task RunAsync_ReplyWithAdvice_ShowsAdviceBeforeFollowUpQuestion()
    {
        const string advice = "Use page numbers because they stay stable.";
        var followUp = "{\"assumptions\":[],\"questions\":[\"Use page numbers? Press Enter to accept.\"],\"advice\":\"" + advice + "\",\"needsHuman\":false,\"requirements\":{\"summary\":\"page-number\"}}";
        var interaction = new ScriptedInteraction("What is better?", string.Empty);
        var client = new ScriptedChatClient(Asking, followUp);
        await RunAsync(client, interaction, autoApprove: false);

        var shown = interaction.Questions[1];
        var adviceAt = shown.IndexOf(advice, StringComparison.Ordinal);
        var questionAt = shown.IndexOf("Use page numbers?", StringComparison.Ordinal);
        Assert.True(adviceAt >= 0 && questionAt > adviceAt);
    }

    [Fact]
    public async Task RunAsync_ModelKeepsAsking_StopsAfterRoundLimit()
    {
        const string stillOpen = """{"assumptions":[],"questions":["Still open?"],"needsHuman":false,"requirements":{"summary":"default"}}""";
        var interaction = new ScriptedInteraction("more", "more", "more", "more");
        var client = new ScriptedChatClient(stillOpen, stillOpen, stillOpen, stillOpen);
        var result = await RunAsync(client, interaction, autoApprove: false);

        Assert.Equal(4, client.Calls);
        Assert.Equal(3, interaction.Questions.Count);
        Assert.Contains("Final round: true", client.Users[3], StringComparison.Ordinal);
        Assert.Contains(result.Assumptions, assumption => assumption == "Assumed a default for: Still open?");
    }

    [Fact]
    public async Task RunAsync_CannotPrompt_KeepsDefaultsAndMakesNoFollowUpCall()
    {
        var client = new ScriptedChatClient(Asking, Revised);
        var result = await RunAsync(client, new SilentInteraction(), autoApprove: false);

        Assert.Equal(1, client.Calls);
        Assert.False(result.NeedsHuman);
        Assert.Contains("offset", result.RequirementsJson, StringComparison.Ordinal);
        Assert.Contains(result.Assumptions, assumption => assumption == "Assumed a default for: Which region?");
    }

    [Fact]
    public async Task RunAsync_Dialogue_SumsTokensOfAllCalls()
    {
        var client = new ScriptedChatClient(Asking, Revised);
        var result = await RunAsync(client, new ScriptedInteraction("page number"), autoApprove: false);

        Assert.Equal(4, result.Tokens!.Input);
        Assert.Equal(6, result.Tokens.Output);
    }

    [Fact]
    public async Task RunAsync_AnswerContainsSecret_RequestIsRedacted()
    {
        const string secret = "super-secret-value";
        var client = new ScriptedChatClient(Asking, Revised);
        var rules = new IRedactionRule[] { new MaskRule(secret) };
        await RunAsync(client, new ScriptedInteraction(secret), autoApprove: false, rules);

        Assert.DoesNotContain(secret, client.Users[1], StringComparison.Ordinal);
        Assert.Contains("[redacted]", client.Users[1], StringComparison.Ordinal);
    }

    [Fact]
    public async Task RunAsync_StringArraysContainObjects_ReadsTheTextAndContinues()
    {
        const string objects = """{"assumptions":[{"text":"one lambda"},{"id":1}],"questions":[{"question":"Page number or cursor?"}],"needsHuman":false,"requirements":{"summary":"store"}}""";
        var interaction = new ScriptedInteraction("page number");
        var client = new ScriptedChatClient(objects);
        var result = await RunAsync(client, interaction, autoApprove: true);

        Assert.Empty(interaction.Questions);
        Assert.Contains(result.Assumptions, assumption => assumption == "one lambda");
        Assert.Contains(result.Assumptions, assumption => assumption == "Assumed a default for: Page number or cursor?");
        Assert.Contains("store", result.RequirementsJson, StringComparison.Ordinal);
    }

    [Fact]
    public async Task RunAsync_InvalidFollowUpJson_FailsAfterOneFormatRetry()
    {
        var client = new ScriptedChatClient(Asking, "not-json", "still-not");
        var result = await RunAsync(client, new ScriptedInteraction("page number"), autoApprove: false);

        Assert.Equal(3, client.Calls);
        Assert.True(result.Failed);
        Assert.Equal("The orchestrator did not return JSON.", result.FailureMessage);
        Assert.DoesNotContain("not-json", client.Users[^1], StringComparison.Ordinal);
    }

    [Fact]
    public async Task RunAsync_PartialScope_KeepsTheRequirementsAndRecordsTheDecline()
    {
        const string reply = """{"assumptions":[],"questions":[],"scope":"partial","decline":"the React page","needsHuman":false,"requirements":{"summary":"bucket"}}""";
        var result = await RunAsync(new ScriptedChatClient(reply), new ScriptedInteraction(), autoApprove: true);

        Assert.False(result.Failed);
        Assert.Contains("bucket", result.RequirementsJson, StringComparison.Ordinal);
        Assert.Contains(result.Assumptions, assumption => assumption.Contains("React page", StringComparison.Ordinal));
    }

    [Fact]
    public async Task RunAsync_Briefs_AreReturnedForTheNamedAgent()
    {
        const string reply = """{"assumptions":[],"questions":[],"briefs":{"developer":"Write the queue only."},"needsHuman":false,"requirements":{"summary":"queue"}}""";
        var client = new ScriptedChatClient(reply);
        var result = await RunAsync(client, new ScriptedInteraction(), autoApprove: true);

        Assert.Equal("Write the queue only.", result.Briefs!["developer"]);
        Assert.Contains("not a programming tool", client.LastSystem, StringComparison.OrdinalIgnoreCase);
    }

    private static async Task<AgentResult> RunAsync(
        ScriptedChatClient client,
        IUserInteraction interaction,
        bool autoApprove,
        IEnumerable<IRedactionRule>? rules = null)
    {
        using var scope = AgentTestHost.Open(client, interaction, rules: rules);
        var orchestrator = scope.Profile("trio").Agents.Single(agent => agent.Role == AgentRole.Orchestrator);
        return await orchestrator.RunAsync(new AgentContext("api", autoApprove), CancellationToken.None);
    }

    private sealed class ScriptedInteraction(params string?[] answers) : IUserInteraction
    {
        private readonly Queue<string?> _answers = new(answers);

        public List<string> Questions { get; } = [];

        public Task<string?> AskAsync(string question, CancellationToken cancellationToken)
        {
            Questions.Add(question);
            return Task.FromResult(_answers.Count == 0 ? string.Empty : _answers.Dequeue());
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
