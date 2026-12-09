using System.Text.Json;

using IacAgent.Core;

namespace IacAgent.Plugins.Gates.Validate;

/// <summary>Runs terraform fmt, init, and validate.</summary>
internal sealed class TerraformFmtValidateGate(IProcessRunner processRunner) : IGate
{
    /// <inheritdoc />
    public string Name => KnownGates.Validate;

    /// <inheritdoc />
    public int Order => 10;

    /// <inheritdoc />
    public async Task<GateResult> CheckAsync(Artifact artifact, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(artifact);
        if (!HasConfiguration(artifact.Directory))
        {
            return new GateResult(Name, false, [NoConfiguration]);
        }

        var issues = new List<GateIssue>();
        issues.AddRange(await RunFmtAsync(artifact.Directory, cancellationToken).ConfigureAwait(false));
        await RunInitAsync(artifact.Directory, issues, cancellationToken).ConfigureAwait(false);
        issues.AddRange(await RunValidateAsync(artifact.Directory, cancellationToken).ConfigureAwait(false));
        return new GateResult(Name, issues.Count == 0, issues);
    }

    /// <summary>
    /// Returned when the top folder holds no Terraform. <c>terraform validate</c> calls an empty
    /// configuration valid, Checkov finds nothing in it and Infracost prices it at zero, so without
    /// this every gate passed a run that built nothing: on 9 December a developer returned only
    /// handler.py and the run was recorded as Succeeded with no resources.
    /// </summary>
    private static readonly GateIssue NoConfiguration = new(
        string.Empty,
        null,
        "no-configuration",
        "error",
        "No Terraform configuration was produced: the project's top folder has no .tf file. Return the Terraform files at the top level, starting with main.tf.");

    /// <summary>
    /// Terraform reads the root module from the top folder only, in either syntax. Files in
    /// subfolders are modules, or nothing, until something at the top level uses them.
    /// </summary>
    private static bool HasConfiguration(string directory)
    {
        return Directory.Exists(directory)
            && Directory.EnumerateFiles(directory, "*", SearchOption.TopDirectoryOnly).Any(IsTerraformFile);
    }

    private static bool IsTerraformFile(string path)
    {
        return path.EndsWith(".tf", StringComparison.OrdinalIgnoreCase)
            || path.EndsWith(".tf.json", StringComparison.OrdinalIgnoreCase);
    }

    private async Task<IReadOnlyList<GateIssue>> RunFmtAsync(string directory, CancellationToken cancellationToken)
    {
        var result = await RunAsync("terraform", ["fmt", "-recursive"], directory, cancellationToken).ConfigureAwait(false);
        if (result.ExitCode == 0)
        {
            return [];
        }

        var message = result.ExitCode < 0
            ? result.StandardError
            : FirstLine(result.StandardError, "terraform fmt failed.");
        return [new GateIssue(string.Empty, null, "terraform-fmt", "error", message)];
    }

    private async Task RunInitAsync(string directory, List<GateIssue> issues, CancellationToken cancellationToken)
    {
        var result = await RunAsync("terraform", ["init", "-backend=false", "-input=false"], directory, cancellationToken).ConfigureAwait(false);
        if (result.ExitCode < 0)
        {
            issues.Add(new GateIssue(string.Empty, null, "terraform-init", "error", result.StandardError));
            return;
        }

        if (result.ExitCode != 0)
        {
            issues.Add(new GateIssue(string.Empty, null, "terraform-init", "error", FirstLine(result.StandardError, "terraform init failed.")));
        }
    }

    private async Task<IReadOnlyList<GateIssue>> RunValidateAsync(string directory, CancellationToken cancellationToken)
    {
        var result = await RunAsync("terraform", ["validate", "-json"], directory, cancellationToken).ConfigureAwait(false);
        if (result.ExitCode < 0)
        {
            return [new GateIssue(string.Empty, null, "terraform-validate", "error", result.StandardError)];
        }

        try
        {
            return TerraformValidateOutputParser.Parse(result.StandardOutput);
        }
        catch (JsonException)
        {
            return [new GateIssue(string.Empty, null, "terraform-validate", "error", FirstLine(result.StandardError, "terraform validate did not return JSON."))];
        }
    }

    private async Task<ProcessResult> RunAsync(
        string fileName,
        IReadOnlyList<string> arguments,
        string directory,
        CancellationToken cancellationToken)
    {
        try
        {
            return await processRunner.RunAsync(fileName, arguments, directory, cancellationToken).ConfigureAwait(false);
        }
        catch (InvalidOperationException exception)
        {
            return new ProcessResult(-1, string.Empty, exception.Message);
        }
    }

    private static string FirstLine(string text, string fallback)
    {
        foreach (var line in text.Split(['\r', '\n'], StringSplitOptions.RemoveEmptyEntries))
        {
            var trimmed = line.Trim();
            if (trimmed.Length > 0)
            {
                return trimmed;
            }
        }

        return fallback;
    }
}
