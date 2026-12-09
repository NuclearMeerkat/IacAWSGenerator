using IacAgent.Host.Benchmark;
using IacAgent.Host.Findings;

namespace IacAgent.Host.Tests.Benchmark;

public sealed class ArchitectureScoreTests
{
    [Fact]
    public void SArch_OneHighFinding_SubtractsTheHeavyWeight()
    {
        var score = ArchitectureScore.SArch(1, new SeverityCounts(0, 1, 0, 0));

        Assert.Equal(0.75m, score);
        Assert.Equal("0.75", FunctionalScore.Format(score));
    }

    [Fact]
    public void SArch_OneCriticalFinding_SubtractsMoreThanHigh()
    {
        Assert.Equal(0.70m, ArchitectureScore.SArch(1, new SeverityCounts(1, 0, 0, 0)));
    }

    [Fact]
    public void SArch_ValidateFailed_IsZero()
    {
        Assert.Equal(0m, ArchitectureScore.SArch(0, new SeverityCounts(0, 0, 0, 0)));
    }

    [Fact]
    public void SArch_ScannerMissing_IsNull()
    {
        Assert.Null(ArchitectureScore.SArch(1, null));
    }

    [Fact]
    public void SArch_PenaltiesPastOne_FloorAtZero()
    {
        Assert.Equal(0m, ArchitectureScore.SArch(1, new SeverityCounts(0, 5, 0, 0)));
    }

    [Fact]
    public void SArch_MediumAndLow_StopAtTheCap()
    {
        Assert.Equal(0.82m, ArchitectureScore.SArch(1, new SeverityCounts(0, 0, 9, 0)));
        Assert.Equal(0.91m, ArchitectureScore.SArch(1, new SeverityCounts(0, 0, 0, 9)));
        Assert.Equal(0.40m, ArchitectureScore.SArch(1, new SeverityCounts(0, 0, 42, 0)));
    }

    /// <summary>
    /// The grade mix Checkov actually produced on the 7 December runs: no critical or high findings,
    /// because free Checkov leaves severity empty and an unmapped id grades low. At the old 0.30 cap
    /// every one of these scored exactly 0.70, which made the term a constant.
    /// </summary>
    [Theory]
    [InlineData(25, 0.63)]
    [InlineData(27, 0.61)]
    [InlineData(29, 0.59)]
    public void SArch_TheObservedGradeMix_StaysBelowTheCapAndVaries(int low, double expected)
    {
        Assert.Equal((decimal)expected, ArchitectureScore.SArch(1, new SeverityCounts(0, 0, 6, low)));
    }

    [Fact]
    public void Grade_OpenSsh_IsHighDespiteThePublishedInfoGrade()
    {
        Assert.Equal(FindingSeverity.High, CheckovSeverityCatalog.Grade("CKV_AWS_24"));
    }

    [Fact]
    public void Grade_PointInTimeRecovery_IsMediumDespiteThePublishedHighGrade()
    {
        Assert.Equal(FindingSeverity.Medium, CheckovSeverityCatalog.Grade("CKV_AWS_28"));
    }

    [Fact]
    public void Grade_AdminPolicy_StaysCritical()
    {
        Assert.Equal(FindingSeverity.Critical, CheckovSeverityCatalog.Grade("CKV_AWS_62"));
    }

    [Fact]
    public void Grade_UnknownId_IsLow()
    {
        Assert.Equal(FindingSeverity.Low, CheckovSeverityCatalog.Grade("CKV_AWS_DOES_NOT_EXIST"));
    }

    [Fact]
    public void CheckovIds_ReadsFailedChecksFromAnArrayReport()
    {
        const string json = """[{"results":{"failed_checks":[{"check_id":"CKV_AWS_24"},{"check_id":"CKV_AWS_28"}]}}]""";

        var counts = CheckovSeverityCatalog.Count(MisconfigFindings.CheckovIds(json)!);

        Assert.Equal(new SeverityCounts(0, 1, 1, 0), counts);
    }

    [Fact]
    public void CheckovIds_SameCheckOnOneResource_CountsOnce()
    {
        const string json = """
            {"results":{"failed_checks":[
              {"check_id":"CKV_AWS_24","resource":"aws_security_group.web"},
              {"check_id":"CKV_AWS_24","resource":"aws_security_group.web"},
              {"check_id":"CKV_AWS_24","resource":"aws_security_group.db"}
            ]}}
            """;

        Assert.Equal(2, MisconfigFindings.CheckovIds(json)!.Count);
    }

    [Fact]
    public void TrivySeverities_SameCheckOnOneResource_CountsOnce()
    {
        const string json = """
            {"Results":[{"Misconfigurations":[
              {"ID":"AVD-AWS-1","Severity":"HIGH","Status":"FAIL","CauseMetadata":{"Resource":"aws_s3_bucket.logs"}},
              {"ID":"AVD-AWS-1","Severity":"HIGH","Status":"FAIL","CauseMetadata":{"Resource":"aws_s3_bucket.logs"}},
              {"ID":"AVD-AWS-2","Severity":"LOW","Status":"FAIL","CauseMetadata":{"Resource":"aws_s3_bucket.logs"}}
            ]}]}
            """;

        Assert.Equal(new SeverityCounts(0, 1, 0, 1), MisconfigFindings.CountTrivy(MisconfigFindings.TrivySeverities(json)!));
    }

    [Fact]
    public void TrivySeverities_IgnoresPassingChecks()
    {
        const string json = """{"Results":[{"Misconfigurations":[{"Severity":"CRITICAL","Status":"FAIL"},{"Severity":"HIGH","Status":"PASS"}]}]}""";

        var counts = MisconfigFindings.CountTrivy(MisconfigFindings.TrivySeverities(json)!);

        Assert.Equal(new SeverityCounts(1, 0, 0, 0), counts);
    }
}
