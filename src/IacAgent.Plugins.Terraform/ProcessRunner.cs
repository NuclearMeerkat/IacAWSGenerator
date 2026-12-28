using System.ComponentModel;
using System.Diagnostics;
using System.Text;

using IacAgent.Core;

namespace IacAgent.Plugins.Terraform;

/// <summary>Runs a tool from PATH on Windows, Linux and macOS, including Windows batch shims such as checkov.cmd.</summary>
internal sealed class ProcessRunner : IProcessRunner
{
    /// <inheritdoc />
    public async Task<ProcessResult> RunAsync(
        string fileName,
        IReadOnlyList<string> arguments,
        string workingDirectory,
        CancellationToken cancellationToken)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(fileName);
        ArgumentNullException.ThrowIfNull(arguments);
        ArgumentException.ThrowIfNullOrWhiteSpace(workingDirectory);
        return await RunAsync(fileName, arguments, workingDirectory, TimeSpan.FromMinutes(3), cancellationToken).ConfigureAwait(false);
    }

    internal async Task<ProcessResult> RunAsync(
        string fileName,
        IReadOnlyList<string> arguments,
        string workingDirectory,
        TimeSpan timeout,
        CancellationToken cancellationToken)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(fileName);
        ArgumentNullException.ThrowIfNull(arguments);
        ArgumentException.ThrowIfNullOrWhiteSpace(workingDirectory);
        var resolved = Resolve(fileName)
            ?? throw new InvalidOperationException($"'{fileName}' was not found on PATH.");

        using var timeoutSource = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        timeoutSource.CancelAfter(timeout);
        using var process = new Process { StartInfo = CreateStartInfo(resolved, arguments, workingDirectory) };
        try
        {
            if (!process.Start())
            {
                throw new InvalidOperationException($"Could not start '{fileName}'.");
            }
        }
        catch (Win32Exception exception) when (exception.NativeErrorCode == 2)
        {
            throw new InvalidOperationException($"'{fileName}' was not found on PATH.", exception);
        }

        var stdoutTask = process.StandardOutput.ReadToEndAsync(timeoutSource.Token);
        var stderrTask = process.StandardError.ReadToEndAsync(timeoutSource.Token);
        try
        {
            await process.WaitForExitAsync(timeoutSource.Token).ConfigureAwait(false);
        }
        catch (OperationCanceledException) when (!cancellationToken.IsCancellationRequested)
        {
            if (!process.HasExited)
            {
                process.Kill(entireProcessTree: true);
            }

            try
            {
                await Task.WhenAll(stdoutTask, stderrTask).ConfigureAwait(false);
            }
            catch (OperationCanceledException)
            {
            }

            throw new InvalidOperationException($"'{fileName}' timed out after {timeout.TotalSeconds:0} seconds.");
        }
        catch (OperationCanceledException)
        {
            if (!process.HasExited)
            {
                process.Kill(entireProcessTree: true);
            }

            throw;
        }

        return new ProcessResult(process.ExitCode, await stdoutTask.ConfigureAwait(false), await stderrTask.ConfigureAwait(false));
    }

    private static ProcessStartInfo CreateStartInfo(
        string resolvedPath,
        IReadOnlyList<string> arguments,
        string workingDirectory)
    {
        var startInfo = new ProcessStartInfo
        {
            WorkingDirectory = workingDirectory,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            UseShellExecute = false,
            CreateNoWindow = true,
            StandardOutputEncoding = Encoding.UTF8,
            StandardErrorEncoding = Encoding.UTF8,
        };
        UsePluginCache(startInfo, resolvedPath);

        var extension = Path.GetExtension(resolvedPath);
        var launchThroughCmd = extension.Equals(".cmd", StringComparison.OrdinalIgnoreCase)
            || extension.Equals(".bat", StringComparison.OrdinalIgnoreCase);
        if (launchThroughCmd)
        {
            startInfo.FileName = Environment.GetEnvironmentVariable("ComSpec") ?? "cmd.exe";
            startInfo.ArgumentList.Add("/d");
            startInfo.ArgumentList.Add("/s");
            startInfo.ArgumentList.Add("/c");
            startInfo.ArgumentList.Add(JoinCommand(resolvedPath, arguments));
            return startInfo;
        }

        startInfo.FileName = resolvedPath;
        foreach (var argument in arguments)
        {
            startInfo.ArgumentList.Add(argument);
        }

        return startInfo;
    }

    private static void UsePluginCache(ProcessStartInfo startInfo, string resolvedPath)
    {
        if (!Path.GetFileNameWithoutExtension(resolvedPath).Equals("terraform", StringComparison.OrdinalIgnoreCase))
        {
            return;
        }

        if (!string.IsNullOrEmpty(Environment.GetEnvironmentVariable("TF_PLUGIN_CACHE_DIR")))
        {
            return;
        }

        // Create, because on Linux the default option returns an empty string when ~/.local/share is missing.
        var localData = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData, Environment.SpecialFolderOption.Create);
        var cache = Path.Combine(localData, "iacagent", "plugin-cache");
        Directory.CreateDirectory(cache);
        startInfo.Environment["TF_PLUGIN_CACHE_DIR"] = cache;
    }

    private static string? Resolve(string fileName)
    {
        if (Path.IsPathRooted(fileName))
        {
            return File.Exists(fileName) ? fileName : null;
        }

        var path = Environment.GetEnvironmentVariable("PATH");
        if (string.IsNullOrEmpty(path))
        {
            return null;
        }

        var extensions = ExecutableExtensions();
        foreach (var directory in path.Split(Path.PathSeparator, StringSplitOptions.RemoveEmptyEntries))
        {
            var trimmed = directory.Trim();
            if (Path.HasExtension(fileName))
            {
                var exact = Path.Combine(trimmed, fileName);
                if (IsExecutable(exact))
                {
                    return exact;
                }

                continue;
            }

            foreach (var extension in extensions)
            {
                var candidate = Path.Combine(trimmed, fileName + extension);
                if (IsExecutable(candidate))
                {
                    return candidate;
                }
            }
        }

        return null;
    }

    /// <summary>Windows finds a command by its extension. Elsewhere the file name is the command.</summary>
    private static string[] ExecutableExtensions()
    {
        if (!OperatingSystem.IsWindows())
        {
            return [string.Empty];
        }

        return Environment.GetEnvironmentVariable("PATHEXT")?.Split(';', StringSplitOptions.RemoveEmptyEntries)
            ?? [".exe", ".cmd", ".bat"];
    }

    /// <summary>Skips a file without an execute bit, as a shell does, so a later PATH entry can still match.</summary>
    private static bool IsExecutable(string path)
    {
        if (!File.Exists(path))
        {
            return false;
        }

        const UnixFileMode AnyExecute = UnixFileMode.UserExecute | UnixFileMode.GroupExecute | UnixFileMode.OtherExecute;
        return OperatingSystem.IsWindows() || (File.GetUnixFileMode(path) & AnyExecute) != 0;
    }

    private static string JoinCommand(string fileName, IReadOnlyList<string> arguments)
    {
        var builder = new StringBuilder(Quote(fileName));
        foreach (var argument in arguments)
        {
            builder.Append(' ');
            builder.Append(Quote(argument));
        }

        return builder.ToString();
    }

    private static string Quote(string value)
    {
        if (value.Contains('"', StringComparison.Ordinal) || value.Contains(' ', StringComparison.Ordinal))
        {
            return "\"" + value.Replace("\"", "\\\"", StringComparison.Ordinal) + "\"";
        }

        return value;
    }
}
