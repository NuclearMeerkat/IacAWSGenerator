using IacAgent.Host.Benchmark;
using IacAgent.Host.Recording;
using IacAgent.Host.Terraform;

namespace IacAgent.Host.Tests.Benchmark;

public sealed class FunctionalScoreTests
{
    [Fact]
    public void VGate_ValidatePassed_ReturnsOne()
    {
        var gates = new RunGateDocument[] { new() { Name = "validate", Passed = true, IssueCount = 0, BlockingCount = 0 } };

        Assert.Equal(1, FunctionalScore.VGate(gates, 1));
    }

    [Fact]
    public void VGate_ValidateFailedOrMissing_ReturnsZero()
    {
        var failed = new RunGateDocument[] { new() { Name = "validate", Passed = false, IssueCount = 1, BlockingCount = 1 } };

        Assert.Equal(0, FunctionalScore.VGate(failed, 1));
        Assert.Equal(0, FunctionalScore.VGate(null, 1));
    }

    [Fact]
    public void VGate_NoResources_ReturnsZero()
    {
        var gates = new RunGateDocument[] { new() { Name = "validate", Passed = true, IssueCount = 0, BlockingCount = 0 } };

        Assert.Equal(0, FunctionalScore.VGate(gates, 0));
    }

    [Fact]
    public void SIntent_HalfTheGroups_ReturnsHalf()
    {
        IReadOnlyList<IntentCheck> expect =
        [
            new([new IntentClause(["aws_lambda_function"], 1, IntentClause.None)]),
            new([new IntentClause(["aws_s3_bucket"], 1, IntentClause.None)]),
        ];
        TerraformResource[] resources = [new("aws_lambda_function", "hello", IntentClause.None)];

        Assert.Equal(0.5m, FunctionalScore.SIntent(expect, resources));
    }

    [Fact]
    public void SIntent_NoExpect_ReturnsNull()
    {
        Assert.Null(FunctionalScore.SIntent(null, []));
        Assert.Null(FunctionalScore.SIntent([], []));
    }

    [Fact]
    public void SIntent_CountAndLiteralAttribute_IgnoresADifferentName()
    {
        IReadOnlyList<IntentCheck> expect =
        [
            new([new IntentClause(["aws_lambda_function"], 2, new Dictionary<string, string> { ["runtime"] = "python3.*" })]),
            new([new IntentClause(["aws_sqs_queue"], 1, new Dictionary<string, string> { ["name"] = "orders" })]),
        ];
        TerraformResource[] resources =
        [
            new("aws_lambda_function", "api", new Dictionary<string, string> { ["runtime"] = "python3.12" }),
            new("aws_lambda_function", "consumer", new Dictionary<string, string> { ["runtime"] = "python3.12" }),
            new("aws_sqs_queue", "dlq", new Dictionary<string, string> { ["name"] = "orders-dlq" }),
        ];

        Assert.Equal(0.5m, FunctionalScore.SIntent(expect, resources));
        Assert.Equal("aws_sqs_queue[name=orders]", expect[1].Label);
    }

    [Fact]
    public void SIntent_Weights_ScoresPassedWeightOverTotal()
    {
        IReadOnlyList<IntentCheck> expect =
        [
            new([new IntentClause(["aws_lambda_event_source_mapping"], 1, IntentClause.None)], 3m),
            new([new IntentClause(["aws_sqs_queue"], 1, IntentClause.None)], 1m),
        ];
        TerraformResource[] resources = [new("aws_lambda_event_source_mapping", "orders", IntentClause.None)];

        Assert.Equal(0.75m, FunctionalScore.SIntent(expect, resources));
    }

    [Fact]
    public void SFunc_ValidateFailed_IsZeroEvenWhenIntentIsComplete()
    {
        Assert.Equal(0m, FunctionalScore.SFunc(0, 1m));
        Assert.Equal("0", FunctionalScore.Format(FunctionalScore.SFunc(0, 1m)));
    }

    [Fact]
    public void SFunc_NoIntent_IsEmpty()
    {
        Assert.Null(FunctionalScore.SFunc(1, null));
        Assert.Equal(string.Empty, FunctionalScore.Format(null));
    }

    [Fact]
    public void SFunc_HalfTheGroupsAndValidatePassed_IsHalf()
    {
        Assert.Equal("0.5", FunctionalScore.Format(FunctionalScore.SFunc(1, 0.5m)));
    }
}
