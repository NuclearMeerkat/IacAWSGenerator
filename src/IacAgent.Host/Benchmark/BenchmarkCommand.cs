using System.Globalization;
using System.Text.Json;
using System.Text.Json.Nodes;

using IacAgent.Core;

using IacAgent.Host.Configuration;
using IacAgent.Host.Recording;

namespace IacAgent.Host.Benchmark;

/// <summary>Runs every suite combination, one after another, and writes results.csv.</summary>
public static class BenchmarkCommand
{
    /// <summary>Runs the suite. Returns the folder that contains results.csv.</summary>
    public static async Task<string> RunAsync(
        string suiteJson,
        string? resumeDirectory,
        string? endpoint,
        int? maxTotalTokens,
        bool verbose,
        string toolVersion,
        Func<GenerateRequest, decimal?, CancellationToken, Task> run,
        CancellationToken cancellationToken,
        IProcessRunner? scanners = null)
    {
        ArgumentNullException.ThrowIfNull(suiteJson);
        ArgumentNullException.ThrowIfNull(run);
        var suite = BenchmarkSuite.Load(suiteJson);
        var root = ResolveRoot(suite.Name, resumeDirectory);
        Directory.CreateDirectory(root);
        var rows = new List<IReadOnlyList<string>>();
        var csvPath = Path.Combine(root, "results.csv");
        foreach (var combination in Combinations(suite, root, endpoint, maxTotalTokens, verbose, toolVersion))
        {
            cancellationToken.ThrowIfCancellationRequested();
            rows.Add(await RunCombinationAsync(combination, run, scanners is null ? null : new MisconfigScanner(scanners), cancellationToken).ConfigureAwait(false));
            await File.WriteAllTextAsync(csvPath, BenchmarkCsv.Format(rows), cancellationToken).ConfigureAwait(false);
        }

        return root;
    }

    private static string ResolveRoot(string suiteName, string? resumeDirectory)
    {
        if (string.IsNullOrWhiteSpace(resumeDirectory))
        {
            var stamp = DateTime.UtcNow.ToString("yyyyMMdd'T'HHmmss'Z'", CultureInfo.InvariantCulture);
            return Path.GetFullPath(Path.Combine("bench", suiteName, stamp));
        }

        if (!Directory.Exists(resumeDirectory))
        {
            throw new InvalidOperationException("The resume folder does not exist.");
        }

        return Path.GetFullPath(resumeDirectory);
    }

    private static IEnumerable<Combination> Combinations(
        BenchmarkSuite suite,
        string root,
        string? endpoint,
        int? maxTotalTokens,
        bool verbose,
        string toolVersion)
    {
        foreach (var task in suite.Tasks)
        {
            foreach (var arm in suite.Arms)
            {
                foreach (var model in suite.Models)
                {
                    foreach (var temperature in suite.Temperatures)
                    {
                        foreach (var security in suite.Security)
                        {
                            foreach (var maxRetries in suite.MaxRetries)
                            {
                                foreach (var scanner in suite.Scanners)
                                {
                                    for (var repeat = 1; repeat <= suite.Repeat; repeat++)
                                    {
                                        yield return new Combination(
                                            task,
                                            arm,
                                            model,
                                            temperature,
                                            security,
                                            maxRetries,
                                            suite.RunTimeoutMinutes,
                                            repeat,
                                            root,
                                            endpoint,
                                            maxTotalTokens,
                                            verbose,
                                            toolVersion)
                                        {
                                            ScannerFolder = suite.Scanners.Count > 1 ? scanner : null,
                                            RevealTrivy = scanner == "checkov+trivy",
                                        };
                                    }
                                }
                            }
                        }
                    }
                }
            }
        }
    }

    private static async Task<IReadOnlyList<string>> RunCombinationAsync(
        Combination combination,
        Func<GenerateRequest, decimal?, CancellationToken, Task> run,
        IArchitectureScanner? architecture,
        CancellationToken cancellationToken)
    {
        var runJson = Path.Combine(combination.Directory, "run.json");
        string? failure = null;
        if (!SamePrompt(runJson, combination.Task.Prompt))
        {
            Directory.CreateDirectory(combination.Directory);
            WriteSeed(combination);
            using var timeout = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
            if (combination.TimeoutMinutes == 0)
            {
                timeout.Cancel();
            }
            else
            {
                timeout.CancelAfter(TimeSpan.FromMinutes(combination.TimeoutMinutes));
            }
            try
            {
                await run(combination.Request(), combination.Task.Budget, timeout.Token).ConfigureAwait(false);
            }
            catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
            {
                throw;
            }
            catch (OperationCanceledException) when (timeout.IsCancellationRequested)
            {
                await MarkTimedOutAsync(combination, cancellationToken).ConfigureAwait(false);
            }
            catch (Exception exception)
            {
                failure = exception.Message;
                AppendBenchLog(combination, exception.Message);
            }

        }

        // Nothing to score and nothing for the scanners to read, so do not spend three tools on it.
        var document = ReadDocument(runJson);
        if (document is null)
        {
            return combination.ErrorRow(failure ?? "The combination failed before run.json was written.");
        }

        var scores = await ScanAsync(architecture, combination.Directory, combination.Task.Usage, document, cancellationToken).ConfigureAwait(false);
        return BenchmarkRow.Read(combination, document, scores);
    }

    private static void WriteSeed(Combination combination)
    {
        foreach (var file in combination.Task.Seed)
        {
            var relative = file.RelativePath.Replace('/', Path.DirectorySeparatorChar);
            var destination = Path.GetFullPath(Path.Combine(combination.Directory, relative));
            var root = Path.GetFullPath(combination.Directory + Path.DirectorySeparatorChar);
            if (!destination.StartsWith(root, StringComparison.OrdinalIgnoreCase))
            {
                continue;
            }

            var parent = Path.GetDirectoryName(destination);
            if (!string.IsNullOrEmpty(parent))
            {
                Directory.CreateDirectory(parent);
            }

            File.WriteAllText(destination, file.Content);
        }
    }

    private static void AppendBenchLog(Combination combination, string message)
    {
        var line = combination.Directory + " " + message.Replace("\r", " ", StringComparison.Ordinal).Replace("\n", " ", StringComparison.Ordinal);
        File.AppendAllText(Path.Combine(combination.Root, "bench.log"), line + Environment.NewLine);
    }

    private static bool SamePrompt(string runJson, string prompt)
    {
        var document = ReadDocument(runJson);
        return document is not null && string.Equals(document.Prompt, prompt, StringComparison.Ordinal);
    }

    private static async Task<ScanResults> ScanAsync(
        IArchitectureScanner? architecture,
        string directory,
        UsageLoad load,
        RunDocument document,
        CancellationToken cancellationToken)
    {
        if (architecture is null || !Directory.Exists(directory))
        {
            return ScanResults.None;
        }

        var checkov = await architecture.CheckovAsync(directory, cancellationToken).ConfigureAwait(false);
        var trivy = await architecture.TrivyAsync(directory, cancellationToken).ConfigureAwait(false);

        // Infracost's Terraform parser is what spent three minutes per iteration on the configurations
        // that did not validate. Pricing one is pointless anyway, so only ask when validate passed.
        if (!FunctionalScore.ValidatePassed(LastGates(document)))
        {
            return new ScanResults(checkov, trivy, null);
        }

        var fixedUsd = await architecture.MonthlyFixedUsdAsync(directory, cancellationToken).ConfigureAwait(false);
        var loadUsd = await architecture.MonthlyLoadUsdAsync(directory, load, cancellationToken).ConfigureAwait(false);
        return new ScanResults(checkov, trivy, fixedUsd, loadUsd);
    }

    private static IReadOnlyList<RunGateDocument>? LastGates(RunDocument document)
    {
        return document.Iterations.Count == 0 ? null : document.Iterations[^1].Gates;
    }

    private static RunDocument? ReadDocument(string runJson)
    {
        if (!File.Exists(runJson))
        {
            return null;
        }

        try
        {
            return JsonSerializer.Deserialize(File.ReadAllText(runJson), RunJsonContext.Default.RunDocument);
        }
        catch (JsonException)
        {
            return null;
        }
    }

    private static async Task MarkTimedOutAsync(Combination combination, CancellationToken cancellationToken)
    {
        var message = $"timed out after {combination.TimeoutMinutes.ToString(CultureInfo.InvariantCulture)} minutes";
        var path = Path.Combine(combination.Directory, "run.json");
        if (!File.Exists(path))
        {
            var document = TimedOutDocument(combination, message);
            await File.WriteAllTextAsync(path, JsonSerializer.Serialize(document, RunJsonContext.Default.RunDocument), cancellationToken).ConfigureAwait(false);
            return;
        }

        var node = JsonNode.Parse(await File.ReadAllTextAsync(path, cancellationToken).ConfigureAwait(false));
        if (node is null)
        {
            return;
        }

        node["outcome"] = nameof(RunOutcome.Cancelled);
        node["error"] = message;
        await File.WriteAllTextAsync(path, node.ToJsonString(new JsonSerializerOptions { WriteIndented = true }), cancellationToken).ConfigureAwait(false);
    }

    private static RunDocument TimedOutDocument(Combination combination, string message)
    {
        var cheap = string.IsNullOrWhiteSpace(combination.Model.Cheap) ? combination.Model.Strong : combination.Model.Cheap;
        return new RunDocument
        {
            SchemaVersion = 3,
            RunId = Guid.NewGuid().ToString("D"),
            StartedAtUtc = DateTime.UtcNow.ToString("yyyy-MM-dd'T'HH:mm:ss.fff'Z'", CultureInfo.InvariantCulture),
            Profile = combination.Profile,
            Prompt = combination.Task.Prompt,
            Security = combination.Security,
            ToolVersion = combination.ToolVersion,
            Tools = new RunToolsDocument { Terraform = string.Empty, Checkov = string.Empty },
            Models = new RunModelsDocument
            {
                Strong = combination.Model.Strong,
                Cheap = cheap,
                Provider = string.IsNullOrWhiteSpace(combination.Endpoint) ? "openrouter" : "local",
                Temperature = combination.Temperature,
                FunctionCalling = FunctionCalling.Label(combination.Request().Tools, 0),
            },
            Tokens = new RunTokensDocument(),
            Iterations = [],
            Files = [],
            Resources = new RunResourcesDocument { Types = new Dictionary<string, int>() },
            Assumptions = [],
            Outcome = nameof(RunOutcome.Cancelled),
            Error = message,
        };
    }
}
