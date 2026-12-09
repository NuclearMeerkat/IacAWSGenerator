using IacAgent.Host.Terraform;

namespace IacAgent.Host.Tests.Terraform;

/// <summary>
/// The shapes here are the real ones, read from <c>terraform providers schema -json</c> against the
/// AWS provider 5.x on 9 December 2026.
/// </summary>
public sealed class ProviderSchemaIndexTests
{
    private static readonly ProviderSchemaIndex Index = new(new Dictionary<string, ResourceShape>(StringComparer.Ordinal)
    {
        // The real attribute list. Note what is absent.
        ["aws_api_gateway_deployment"] = new(
            ["created_date", "description", "execution_arn", "id", "invoke_url", "rest_api_id", "stage_description", "stage_name", "triggers", "variables"],
            ["canary_settings"]),
        ["aws_s3_bucket"] = new(["acl", "bucket", "id", "tags", "tags_all"], ["cors_rule", "lifecycle_rule"]),
        ["data.aws_caller_identity"] = new(["account_id", "arn", "id"], []),
    });

    /// <summary>
    /// The 6 December failure. <c>tags</c> on <c>aws_api_gateway_deployment</c> is not a version
    /// mismatch — the resource accepts no such argument at any 5.x release, so the model invented it.
    /// Catching invented arguments is the larger share of this tool's value.
    /// </summary>
    [Fact]
    public void Describe_InventedAttribute_SaysNoAndListsWhatIsAccepted()
    {
        var answer = Index.Describe("aws_api_gateway_deployment", "tags");

        Assert.StartsWith("No.", answer, StringComparison.Ordinal);
        Assert.Contains("does not accept tags", answer, StringComparison.Ordinal);
        Assert.Contains("stage_name", answer, StringComparison.Ordinal);
    }

    [Fact]
    public void Describe_SupportedAttribute_SaysHowToWriteIt()
    {
        var answer = Index.Describe("aws_s3_bucket", "tags");

        Assert.StartsWith("Yes.", answer, StringComparison.Ordinal);
        Assert.Contains("tags = ...", answer, StringComparison.Ordinal);
    }

    /// <summary>
    /// A nested block assigned with <c>=</c> is a second error, so the answer distinguishes the two
    /// rather than saying only that the name exists.
    /// </summary>
    [Fact]
    public void Describe_NestedBlock_SaysItIsABlockNotAnArgument()
    {
        var answer = Index.Describe("aws_api_gateway_deployment", "canary_settings");

        Assert.Contains("is a nested block", answer, StringComparison.Ordinal);
        Assert.Contains("canary_settings { ... }", answer, StringComparison.Ordinal);
    }

    [Fact]
    public void Describe_NoAttributeAsked_ListsTheArgumentsAndTheBlocks()
    {
        var answer = Index.Describe("aws_s3_bucket", null);

        Assert.Contains("accepts these arguments", answer, StringComparison.Ordinal);
        Assert.Contains("bucket", answer, StringComparison.Ordinal);
        Assert.Contains("Its nested blocks are: cors_rule, lifecycle_rule.", answer, StringComparison.Ordinal);
    }

    [Fact]
    public void Describe_UnknownType_OffersTheNearestNames()
    {
        var answer = Index.Describe("aws_s3", null);

        Assert.Contains("no resource type named aws_s3", answer, StringComparison.Ordinal);
        Assert.Contains("aws_s3_bucket", answer, StringComparison.Ordinal);
    }

    [Fact]
    public void Describe_UnknownTypeWithNoNearMatch_SaysSoPlainly()
    {
        var answer = Index.Describe("google_storage_bucket", "name");

        Assert.Equal("There is no resource type named google_storage_bucket in this provider.", answer);
    }

    [Fact]
    public void Describe_DataSource_IsFoundUnderItsPrefix()
    {
        var answer = Index.Describe("data.aws_caller_identity", "account_id");

        Assert.StartsWith("Yes.", answer, StringComparison.Ordinal);
    }

    [Fact]
    public void Describe_ResourceWithNoBlocks_SaysNothingAboutBlocks()
    {
        var answer = Index.Describe("data.aws_caller_identity", null);

        Assert.DoesNotContain("nested blocks", answer, StringComparison.Ordinal);
    }

    /// <summary>
    /// Some resources accept well over a hundred arguments. A complete list stops being readable and
    /// starts being a context cost, so it is capped and says how many were left out.
    /// </summary>
    [Fact]
    public void Describe_ManyArguments_CapsTheListAndSaysHowManyRemain()
    {
        var many = Enumerable.Range(0, 60).Select(index => "attr_" + index.ToString(System.Globalization.CultureInfo.InvariantCulture)).ToList();
        var index = new ProviderSchemaIndex(new Dictionary<string, ResourceShape>(StringComparer.Ordinal)
        {
            ["aws_big"] = new(many, []),
        });

        var answer = index.Describe("aws_big", "nope");

        Assert.Contains("and 20 more", answer, StringComparison.Ordinal);
    }
}
