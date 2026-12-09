using IacAgent.Core;
using IacAgent.Plugins.Gates.Validate;

namespace IacAgent.Plugins.Gates.Tests.Validate;

public sealed class TerraformFmtValidateGateTests : IDisposable
{
    private readonly string _directory = Directory.CreateTempSubdirectory("iacagent-validate-").FullName;

    public void Dispose()
    {
        Directory.Delete(_directory, recursive: true);
    }

    [Fact]
    public async Task CheckAsync_FmtExitZero_HasNoFmtIssue()
    {
        var gate = new TerraformFmtValidateGate(new FmtProcessRunner(0, string.Empty));

        var result = await gate.CheckAsync(new Artifact(Project("main.tf"), []), CancellationToken.None);

        Assert.True(result.Passed);
        Assert.DoesNotContain(result.Issues, issue => issue.RuleId == "terraform-fmt");
    }

    [Fact]
    public async Task CheckAsync_FmtExitNonZero_ReturnsOneBlockingIssue()
    {
        var gate = new TerraformFmtValidateGate(new FmtProcessRunner(2, "Invalid character"));

        var result = await gate.CheckAsync(new Artifact(Project("main.tf"), []), CancellationToken.None);

        Assert.False(result.Passed);
        var issue = Assert.Single(result.Issues);
        Assert.Equal("terraform-fmt", issue.RuleId);
        Assert.Equal("Invalid character", issue.Message);
        Assert.True(issue.IsBlocking);
    }

    /// <summary>Terraform calls an empty folder valid; on 9 December that passed a run that built nothing.</summary>
    [Fact]
    public async Task CheckAsync_NoTerraformFiles_FailsWithoutRunningTerraform()
    {
        var runner = new FmtProcessRunner(0, string.Empty);
        var gate = new TerraformFmtValidateGate(runner);
        File.WriteAllText(Path.Combine(_directory, "handler.py"), "def handler(e, c): pass");

        var result = await gate.CheckAsync(new Artifact(_directory, []), CancellationToken.None);

        Assert.False(result.Passed);
        var issue = Assert.Single(result.Issues);
        Assert.Equal("no-configuration", issue.RuleId);
        Assert.True(issue.IsBlocking);
        Assert.Equal(0, runner.Calls);
    }

    [Fact]
    public async Task CheckAsync_TerraformOnlyInASubfolder_Fails()
    {
        var gate = new TerraformFmtValidateGate(new FmtProcessRunner(0, string.Empty));
        Directory.CreateDirectory(Path.Combine(_directory, "infra"));
        File.WriteAllText(Path.Combine(_directory, "infra", "main.tf"), "resource \"aws_s3_bucket\" \"b\" {}");

        var result = await gate.CheckAsync(new Artifact(_directory, []), CancellationToken.None);

        Assert.Equal("no-configuration", Assert.Single(result.Issues).RuleId);
    }

    [Theory]
    [InlineData("main.tf")]
    [InlineData("main.tf.json")]
    public async Task CheckAsync_TopLevelConfiguration_RunsTerraformAsBefore(string name)
    {
        var runner = new FmtProcessRunner(0, string.Empty);
        var gate = new TerraformFmtValidateGate(runner);

        var result = await gate.CheckAsync(new Artifact(Project(name), []), CancellationToken.None);

        Assert.DoesNotContain(result.Issues, issue => issue.RuleId == "no-configuration");
        Assert.True(runner.Calls > 0);
    }

    private string Project(string name)
    {
        File.WriteAllText(Path.Combine(_directory, name), string.Empty);
        return _directory;
    }
}
