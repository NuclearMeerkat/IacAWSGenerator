using IacAgent.Host.Benchmark;

namespace IacAgent.Host.Tests.Benchmark;

public sealed class MonthlyCostReaderTests
{
    /// <summary>The shape 2.21.0 returns: the total lives under summary as a string.</summary>
    [Fact]
    public void FixedUsd_ScanSummary_ReadsTheTotal()
    {
        const string output = """
            {"currency":"USD","summary":{"resources":6,"costed_resources":5,"free_resources":1,"total_monthly_cost":"52.18"}}
            """;

        Assert.Equal(52.18m, MonthlyCostReader.FixedUsd(output));
    }

    /// <summary>
    /// A serverless design with no usage file. Every component is metered per request, so the honest
    /// answer is zero rather than absent, and the two must stay distinguishable.
    /// </summary>
    [Fact]
    public void FixedUsd_NothingWithAFixedCharge_IsZeroNotNull()
    {
        const string output = """
            {"currency":"USD","summary":{"resources":25,"costed_resources":8,"free_resources":17,"total_monthly_cost":"0"}}
            """;

        Assert.Equal(0m, MonthlyCostReader.FixedUsd(output));
    }

    [Fact]
    public void FixedUsd_LegacyTopLevelTotal_IsStillRead()
    {
        Assert.Equal(12.5m, MonthlyCostReader.FixedUsd("""{"totalMonthlyCost":"12.50","currency":"USD"}"""));
    }

    [Fact]
    public void FixedUsd_LeadingBanner_IsSkipped()
    {
        const string output = """
            Update: a new version of Infracost is available
            {"summary":{"total_monthly_cost":"3"}}
            """;

        Assert.Equal(3m, MonthlyCostReader.FixedUsd(output));
    }

    [Fact]
    public void FixedUsd_NoTotal_IsNull()
    {
        Assert.Null(MonthlyCostReader.FixedUsd("""{"summary":{"resources":0}}"""));
    }

    [Fact]
    public void FixedUsd_NotJson_IsNull()
    {
        Assert.Null(MonthlyCostReader.FixedUsd("infracost: command failed"));
        Assert.Null(MonthlyCostReader.FixedUsd("{ not json"));
    }
}
