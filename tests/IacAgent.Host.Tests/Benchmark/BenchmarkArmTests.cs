using IacAgent.Core;
using IacAgent.Host.Benchmark;

namespace IacAgent.Host.Tests.Benchmark;

/// <summary>
/// Profiles differ only in agent count, with the gates, the repair loop and the ownership rules held
/// constant, so a table of profiles measures the one thing this project is not about. An arm names
/// the layer of machinery instead.
/// </summary>
public sealed class BenchmarkArmTests
{
    [Fact]
    public void Load_Arms_CarryTheirOwnMachinery()
    {
        var suite = Load("""
            "arms": [
              { "name": "solo", "profile": "solo", "ungated": true },
              { "name": "full-notools", "profile": "full" },
              { "name": "full", "profile": "full", "tools": true }
            ]
            """);

        Assert.Equal(["solo", "full-notools", "full"], suite.Arms.Select(arm => arm.Name));
        Assert.Equal(["solo", "full", "full"], suite.Arms.Select(arm => arm.Profile));
        Assert.Equal([true, false, false], suite.Arms.Select(arm => arm.Ungated));
        Assert.Equal([false, false, true], suite.Arms.Select(arm => arm.Tools));
    }

    /// <summary>Suites written before arms existed keep working, as one gated arm per profile.</summary>
    [Fact]
    public void Load_ProfilesOnly_BecomesOneGatedArmEach()
    {
        var suite = Load("\"profiles\": [\"solo\", \"trio\"]");

        Assert.Equal(["solo", "trio"], suite.Arms.Select(arm => arm.Name));
        Assert.All(suite.Arms, arm => Assert.False(arm.Ungated));
        Assert.All(suite.Arms, arm => Assert.False(arm.Tools));
    }

    /// <summary>Two arms over one profile need distinct names, because the name is the folder.</summary>
    [Fact]
    public void Load_TwoArmsShareAName_IsRejected()
    {
        var error = Assert.Throws<InvalidOperationException>(() => Load("""
            "arms": [
              { "name": "full", "profile": "full" },
              { "name": "full", "profile": "full", "tools": true }
            ]
            """));

        Assert.Contains("share a name", error.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void Load_ArmWithoutAProfile_IsRejected()
    {
        var error = Assert.Throws<InvalidOperationException>(() => Load("""
            "arms": [ { "name": "nameless" } ]
            """));

        Assert.Contains("needs a profile", error.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void Load_ArmNameThatCannotBeAFolder_IsRejected()
    {
        var error = Assert.Throws<InvalidOperationException>(() => Load("""
            "arms": [ { "name": "a/b", "profile": "full" } ]
            """));

        Assert.Contains("cannot be a folder", error.Message, StringComparison.Ordinal);
    }

    /// <summary>The arm decides what the run is asked to do, and the folder it lands in.</summary>
    [Fact]
    public void Request_CarriesTheArmsMachinery()
    {
        var bare = Combination(new BenchmarkArm("solo", "solo", Ungated: true, Tools: false));
        var full = Combination(new BenchmarkArm("full", "full", Ungated: false, Tools: true));

        Assert.True(bare.Request().Ungated);
        Assert.False(bare.Request().Tools.Enabled);
        Assert.False(full.Request().Ungated);
        Assert.True(full.Request().Tools.Enabled);
        Assert.Equal("full", full.Request().Profile);
    }

    /// <summary>
    /// Two arms over the same profile must not share a directory, or the second would resume the
    /// first and the comparison would read one run twice.
    /// </summary>
    [Fact]
    public void Directory_IsPerArmNotPerProfile()
    {
        var notools = Combination(new BenchmarkArm("full-notools", "full", false, false));
        var tools = Combination(new BenchmarkArm("full", "full", false, true));

        Assert.NotEqual(notools.Directory, tools.Directory);
        Assert.Contains("full-notools", notools.Directory, StringComparison.Ordinal);
    }

    private static Host.Benchmark.Combination Combination(BenchmarkArm arm)
    {
        return new Host.Benchmark.Combination(
            new BenchmarkTask("t", "hello", null, null),
            arm,
            new BenchmarkModel("m", null),
            "0.2",
            "baseline",
            null,
            15,
            1,
            "root",
            null,
            null,
            false,
            "v");
    }

    private static BenchmarkSuite Load(string armsOrProfiles)
    {
        return BenchmarkSuite.Load($$"""
            {
              "name": "s",
              "repeat": 1,
              {{armsOrProfiles}},
              "models": [{ "strong": "m" }],
              "temperatures": [0.2],
              "security": ["baseline"],
              "runTimeoutMinutes": 5,
              "tasks": [{ "id": "t", "prompt": "hello" }]
            }
            """);
    }
}
