using IacAgent.Host.Benchmark;

namespace IacAgent.Host.Tests.Benchmark;

public sealed class ArchitectureScoreTests
{
    [Fact]
    public void SArch_OneHighFinding_SubtractsTheHeavyWeight()
    {
        var score = ArchitectureScore.SArch(1, new SeverityCounts(1, 0));

        Assert.Equal(0.75m, score);
        Assert.Equal("0.75", FunctionalScore.Format(score));
    }

    [Fact]
    public void SArch_ValidateFailed_IsZero()
    {
        Assert.Equal(0m, ArchitectureScore.SArch(0, new SeverityCounts(0, 0)));
    }

    [Fact]
    public void SArch_ScannerMissing_IsNull()
    {
        Assert.Null(ArchitectureScore.SArch(1, null));
    }

    [Fact]
    public void SArch_PenaltiesPastOne_FloorAtZero()
    {
        Assert.Equal(0m, ArchitectureScore.SArch(1, new SeverityCounts(5, 0)));
    }

    [Fact]
    public void IsHigh_OpenSsh_IsHeavyDespiteThePublishedInfoGrade()
    {
        Assert.True(CheckovSeverityCatalog.IsHigh("CKV_AWS_24"));
    }

    [Fact]
    public void IsHigh_PointInTimeRecovery_IsLightDespiteThePublishedHighGrade()
    {
        Assert.False(CheckovSeverityCatalog.IsHigh("CKV_AWS_28"));
    }

    [Fact]
    public void IsHigh_AdminPolicy_StaysHeavy()
    {
        Assert.True(CheckovSeverityCatalog.IsHigh("CKV_AWS_62"));
    }

    [Fact]
    public void IsHigh_UnknownId_IsLight()
    {
        Assert.False(CheckovSeverityCatalog.IsHigh("CKV_AWS_DOES_NOT_EXIST"));
    }

    [Fact]
    public void CheckovIds_ReadsFailedChecksFromAnArrayReport()
    {
        const string json = """[{"results":{"failed_checks":[{"check_id":"CKV_AWS_24"},{"check_id":"CKV_AWS_28"}]}}]""";

        var counts = CheckovSeverityCatalog.Count(MisconfigFindings.CheckovIds(json)!);

        Assert.Equal(new SeverityCounts(1, 1), counts);
    }

    [Fact]
    public void TrivySeverities_IgnoresPassingChecks()
    {
        const string json = """{"Results":[{"Misconfigurations":[{"Severity":"CRITICAL","Status":"FAIL"},{"Severity":"HIGH","Status":"PASS"}]}]}""";

        var counts = MisconfigFindings.CountTrivy(MisconfigFindings.TrivySeverities(json)!);

        Assert.Equal(new SeverityCounts(1, 0), counts);
    }
}
