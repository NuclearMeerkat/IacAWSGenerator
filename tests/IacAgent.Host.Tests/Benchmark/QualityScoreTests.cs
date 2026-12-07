using IacAgent.Host.Benchmark;

namespace IacAgent.Host.Tests.Benchmark;

public sealed class QualityScoreTests
{
    [Fact]
    public void SQuality_FullScores_IsOneHundred()
    {
        Assert.Equal(100m, QualityScore.SQuality(1m, 1m));
    }

    [Fact]
    public void SQuality_IntentMissed_IsZero()
    {
        Assert.Equal(0m, QualityScore.SQuality(0m, 1m));
    }

    [Fact]
    public void SQuality_NoSecurityScore_KeepsSeventyPercent()
    {
        Assert.Equal(70m, QualityScore.SQuality(1m, 0m));
    }

    [Fact]
    public void SQuality_PartialIntent_MultipliesTheAdjustment()
    {
        Assert.Equal(50m, QualityScore.SQuality(0.5m, 1m));
    }

    [Fact]
    public void SQuality_MissingArchitecture_IsNull()
    {
        Assert.Null(QualityScore.SQuality(1m, null));
    }

    [Fact]
    public void SQuality_MissingIntent_IsNull()
    {
        Assert.Null(QualityScore.SQuality(null, 1m));
    }

    /// <summary>Time describes the run, not the configuration, so it must not move the quality score.</summary>
    [Fact]
    public void SQuality_IgnoresTime()
    {
        Assert.Equal(QualityScore.BaseWeight + QualityScore.ArchWeight, 1m);
    }

    [Fact]
    public void Efficiency_OneDollar_EqualsQuality()
    {
        Assert.Equal(80m, QualityScore.Efficiency(80m, 1m));
    }

    [Fact]
    public void Efficiency_QuadrupleCost_HalvesTheScore()
    {
        Assert.Equal(40m, QualityScore.Efficiency(80m, 4m));
    }

    [Fact]
    public void Efficiency_MissingOrZeroCost_IsNull()
    {
        Assert.Null(QualityScore.Efficiency(80m, null));
        Assert.Null(QualityScore.Efficiency(80m, 0m));
    }

    [Fact]
    public void Efficiency_MissingQuality_IsNull()
    {
        Assert.Null(QualityScore.Efficiency(null, 1m));
    }
}
