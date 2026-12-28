using IacAgent.Plugins.Terraform;

namespace IacAgent.Host.Tests;

public sealed class ProcessRunnerTests
{
    [Fact]
    public async Task RunAsync_Timeout_StopsTheProcess()
    {
        var runner = new ProcessRunner();
        (string FileName, string[] Arguments) slow = OperatingSystem.IsWindows()
            ? ("cmd.exe", ["/c", "ping", "-n", "30", "127.0.0.1"])
            : ("sleep", ["30"]);

        var exception = await Assert.ThrowsAsync<InvalidOperationException>(() => runner.RunAsync(
            slow.FileName,
            slow.Arguments,
            Path.GetTempPath(),
            TimeSpan.FromSeconds(1),
            CancellationToken.None));

        Assert.Contains("timed out", exception.Message, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public async Task RunAsync_TerraformWithoutCacheVariable_SetsPluginCache()
    {
        var directory = Directory.CreateTempSubdirectory("iacagent-").FullName;
        var originalPath = Environment.GetEnvironmentVariable("PATH");
        var originalCache = Environment.GetEnvironmentVariable("TF_PLUGIN_CACHE_DIR");
        try
        {
            await WriteFakeTerraformAsync(directory);
            Environment.SetEnvironmentVariable("TF_PLUGIN_CACHE_DIR", null);
            Environment.SetEnvironmentVariable("PATH", directory + Path.PathSeparator + originalPath);
            var result = await new ProcessRunner().RunAsync("terraform", [], directory, CancellationToken.None);

            Assert.Contains(Path.Combine("iacagent", "plugin-cache"), result.StandardOutput, StringComparison.OrdinalIgnoreCase);
        }
        finally
        {
            Environment.SetEnvironmentVariable("PATH", originalPath);
            Environment.SetEnvironmentVariable("TF_PLUGIN_CACHE_DIR", originalCache);
            Directory.Delete(directory, recursive: true);
        }
    }

    [UnixFact]
    public async Task RunAsync_FileWithoutExecuteBitEarlierOnPath_RunsTheExecutableOne()
    {
        const string Tool = "iacagent-lookup-probe";
        var directory = Directory.CreateTempSubdirectory("iacagent-").FullName;
        var originalPath = Environment.GetEnvironmentVariable("PATH");
        try
        {
            var plain = Directory.CreateDirectory(Path.Combine(directory, "plain")).FullName;
            var executable = Directory.CreateDirectory(Path.Combine(directory, "executable")).FullName;
            await File.WriteAllTextAsync(Path.Combine(plain, Tool), "not a program");
            await File.WriteAllTextAsync(Path.Combine(executable, Tool), "#!/bin/sh\necho found\n");
            if (!OperatingSystem.IsWindows())
            {
                File.SetUnixFileMode(Path.Combine(plain, Tool), UnixFileMode.UserRead | UnixFileMode.UserWrite);
                File.SetUnixFileMode(Path.Combine(executable, Tool), UnixFileMode.UserRead | UnixFileMode.UserExecute);
            }

            Environment.SetEnvironmentVariable("PATH", string.Join(Path.PathSeparator, plain, executable, originalPath));

            var result = await new ProcessRunner().RunAsync(Tool, [], directory, CancellationToken.None);

            Assert.Equal("found", result.StandardOutput.Trim());
        }
        finally
        {
            Environment.SetEnvironmentVariable("PATH", originalPath);
            Directory.Delete(directory, recursive: true);
        }
    }

    /// <summary>Writes a terraform that prints the plugin cache it was given.</summary>
    private static async Task WriteFakeTerraformAsync(string directory)
    {
        if (OperatingSystem.IsWindows())
        {
            await File.WriteAllTextAsync(Path.Combine(directory, "terraform.cmd"), "@echo off\r\necho %TF_PLUGIN_CACHE_DIR%\r\n");
            return;
        }

        var path = Path.Combine(directory, "terraform");
        await File.WriteAllTextAsync(path, "#!/bin/sh\necho \"$TF_PLUGIN_CACHE_DIR\"\n");
        File.SetUnixFileMode(path, UnixFileMode.UserRead | UnixFileMode.UserExecute);
    }
}
