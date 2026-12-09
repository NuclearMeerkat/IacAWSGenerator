using IacAgent.Core;
using IacAgent.Host.Analyse;

namespace IacAgent.Host.Tests.Analyse;

public sealed class FindingListTests
{
    [Fact]
    public void From_NumbersFindingsSoAPersonCanNameOne()
    {
        var findings = FindingList.From([
            new GateResult("checkov", false, [
                new GateIssue("main.tf", 3, "CKV_AWS_18", "LOW", "no logging", false),
                new GateIssue("main.tf", 1, "CKV_AWS_24", "HIGH", "ssh open", true),
            ]),
        ]);

        Assert.Equal(["F1", "F2"], findings.Select(finding => finding.Id));
        Assert.Equal("CKV_AWS_24", findings[0].RuleId);
    }

    /// <summary>
    /// Checkov's free tier leaves severity empty, so every finding would read UNKNOWN and a list of
    /// eight would be unorderable. The published grade table separates them.
    /// </summary>
    [Fact]
    public void From_CheckovWithNoSeverity_IsGradedFromTheTable()
    {
        var findings = FindingList.From([
            new GateResult("checkov", false, [new GateIssue("main.tf", 1, "CKV_AWS_24", "UNKNOWN", "ssh open", true)]),
        ]);

        Assert.Equal("HIGH", Assert.Single(findings).Severity);
    }

    [Fact]
    public void From_ScannerGaveASeverity_KeepsIt()
    {
        var findings = FindingList.From([
            new GateResult("checkov", false, [new GateIssue("main.tf", 1, "CKV_AWS_24", "critical", "ssh open", true)]),
        ]);

        Assert.Equal("CRITICAL", Assert.Single(findings).Severity);
    }

    [Fact]
    public void From_NonSecurityGate_IsNotGradedFromTheCheckovTable()
    {
        var findings = FindingList.From([
            new GateResult("validate", false, [new GateIssue("main.tf", 1, "terraform-validate", string.Empty, "broken", true)]),
        ]);

        var finding = Assert.Single(findings);
        Assert.Equal("UNKNOWN", finding.Severity);
        Assert.Equal("validate", finding.Kind);
    }

    /// <summary>
    /// Two analyses of unchanged files must produce the same ids, or <c>--fix F2</c> would mean
    /// something different each time it is typed. Ordering is total: severity, then file, line, rule.
    /// </summary>
    [Fact]
    public void From_SameInputInAnyOrder_ProducesTheSameIds()
    {
        var first = new GateIssue("b.tf", 2, "CKV_AWS_18", "LOW", "one", false);
        var second = new GateIssue("a.tf", 9, "CKV_AWS_19", "LOW", "two", false);

        var forward = FindingList.From([new GateResult("checkov", false, [first, second])]);
        var backward = FindingList.From([new GateResult("checkov", false, [second, first])]);

        Assert.Equal(
            forward.Select(finding => finding.Id + finding.RuleId),
            backward.Select(finding => finding.Id + finding.RuleId));
    }

    [Fact]
    public void From_NothingFound_IsEmpty()
    {
        Assert.Empty(FindingList.From([new GateResult("checkov", true, [])]));
    }

    [Fact]
    public void From_CostGate_IsKindCost()
    {
        var findings = FindingList.From([
            new GateResult("infracost", false, [new GateIssue(string.Empty, null, "budget-exceeded", "error", "over budget", true)]),
        ]);

        Assert.Equal("cost", Assert.Single(findings).Kind);
    }
}
