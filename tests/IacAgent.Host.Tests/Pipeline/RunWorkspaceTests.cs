using System.Text.Json;

using IacAgent.Host.Pipeline;

namespace IacAgent.Host.Tests.Pipeline;

public sealed class RunWorkspaceTests
{
    [Fact]
    public void Publish_CopiesTheRunUnderIacagentRuns_AndKeepsTheRootCopy()
    {
        var workspace = Directory.CreateTempSubdirectory("iacagent-ws-").FullName;
        var output = Directory.CreateTempSubdirectory("iacagent-out-").FullName;
        try
        {
            File.WriteAllText(Path.Combine(workspace, "main.tf"), "resource \"aws_s3_bucket\" \"logs\" {}\n");
            File.WriteAllText(Path.Combine(workspace, "run.json"), """{"runId":"run-1","files":["main.tf"]}""");

            RunWorkspace.Publish(workspace, output);

            Assert.True(File.Exists(Path.Combine(output, "run.json")));
            Assert.True(File.Exists(Path.Combine(output, "main.tf")));
            var archived = Path.Combine(output, ".iacagent", "runs", "run-1", "run.json");
            Assert.True(File.Exists(archived));
            Assert.True(File.Exists(Path.Combine(output, ".iacagent", "runs", "run-1", "main.tf")));
            using var json = JsonDocument.Parse(File.ReadAllText(archived));
            Assert.Equal("run-1", json.RootElement.GetProperty("runId").GetString());
        }
        finally
        {
            Directory.Delete(workspace, recursive: true);
            Directory.Delete(output, recursive: true);
        }
    }
}
