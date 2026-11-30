using IacAgent.Host.Benchmark;

namespace IacAgent.Host.Tests.Benchmark;

public sealed class QualityScoreTests
{
    [Fact]
    public void SQuality_FullScores_IsOneHundred()
    {
        Assert.Equal(100m, QualityScore.SQuality(1, 1m, 1m, 1m));
    }

    [Fact]
    public void SQuality_ValidateFailed_IsZero()
    {
        Assert.Equal(0m, QualityScore.SQuality(0, 1m, 1m, 1m));
    }

    [Fact]
    public void SQuality_WeightedMix_UsesTheStatedWeights()
    {
        var score = QualityScore.SQuality(1, 1m, 0.5m, 0.5m);

        Assert.Equal(80m, score);
    }

    [Fact]
    public void SQuality_MissingArchitecture_IsNull()
    {
        Assert.Null(QualityScore.SQuality(1, 1m, null, 1m));
    }

    [Fact]
    public void Efficiency_OneDollarAndOneSecond_EqualsQuality()
    {
        var efficiency = QualityScore.Efficiency(80m, 0.999m, 1000, 0);

        Assert.Equal(80m, efficiency);
    }

    [Fact]
    public void Efficiency_MissingCost_IsNull()
    {
        Assert.Null(QualityScore.Efficiency(80m, null, 1000, 0));
    }
}
