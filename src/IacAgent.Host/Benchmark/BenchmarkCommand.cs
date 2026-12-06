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
            foreach (var profile in suite.Profiles)
            {
                foreach (var model in suite.Models)
                {
                    foreach (var temperature in suite.Temperatures)
                    {
                        foreach (var security in suite.Security)
                        {
                            foreach (var maxRetries in suite.MaxRetries)
                            {
                                for (var repeat = 1; repeat <= suite.Repeat; repeat++)
                                {
                                    yield return new Combination(
                                        task,
                                        profile,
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
                                        toolVersion);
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
        if (!SamePrompt(runJson, combination.Task.Prompt))
        {
            Directory.CreateDirectory(combination.Directory);
            using var timeout = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
            if (combination.TimeoutMinutes == 0)
            {
                timeout.Cancel();
            }
            else
            {
                timeout.CancelAfter(TimeSpan.FromMinutes(combination.TimeoutMinutes));
            }
            string? failure = null;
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

            if (failure is not null && !File.Exists(runJson))
            {
                return combination.ErrorRow(failure);
            }
        }

        var scores = await ScanAsync(architecture, combination.Directory, cancellationToken).ConfigureAwait(false);
        return File.Exists(runJson) ? ReadRow(combination, runJson, scores) : combination.ErrorRow("The combination failed before run.json was written.");
    }

    private static void AppendBenchLog(Combination combination, string message)
    {
        var line = combination.Directory + " " + message.Replace("\r", " ", StringComparison.Ordinal).Replace("\n", " ", StringComparison.Ordinal);
        File.AppendAllText(Path.Combine(combination.Root, "bench.log"), line + Environment.NewLine);
    }

    private static bool SamePrompt(string runJson, string prompt)
    {
        if (!File.Exists(runJson))
        {
            return false;
        }

        try
        {
            var document = JsonSerializer.Deserialize(File.ReadAllText(runJson), RunJsonContext.Default.RunDocument);
            return document is not null && string.Equals(document.Prompt, prompt, StringComparison.Ordinal);
        }
        catch (JsonException)
        {
            return false;
        }
    }

    private static async Task<(SeverityCounts? Checkov, SeverityCounts? Trivy)> ScanAsync(
        IArchitectureScanner? architecture,
        string directory,
        CancellationToken cancellationToken)
    {
        if (architecture is null || !Directory.Exists(directory))
        {
            return (null, null);
        }

        var checkov = await architecture.CheckovAsync(directory, cancellationToken).ConfigureAwait(false);
        var trivy = await architecture.TrivyAsync(directory, cancellationToken).ConfigureAwait(false);
        return (checkov, trivy);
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

    private static IReadOnlyList<string> ReadRow(Combination combination, string runJson, (SeverityCounts? Checkov, SeverityCounts? Trivy) scores)
    {
        try
        {
            var document = JsonSerializer.Deserialize(File.ReadAllText(runJson), RunJsonContext.Default.RunDocument);
            if (document is null)
            {
                return combination.ErrorRow("run.json could not be read.");
            }

            var last = document.Iterations.Count == 0 ? null : document.Iterations[^1];
            var source = GeneratedTerraform.Read(Path.GetDirectoryName(runJson) ?? string.Empty);
            var (intentMet, missingGroups) = IntentColumns(combination.Task.Expect, source);
            var vGate = FunctionalScore.VGate(last?.Gates, source.ResourceCount);
            var sFunc = FunctionalScore.SFunc(vGate, FunctionalScore.SIntent(combination.Task.Expect, source));
            var sArch = ArchitectureScore.SArch(vGate, scores.Checkov);
            var sTrivy = ArchitectureScore.SArch(vGate, scores.Trivy);
            var genMs = PerformanceScore.GenMs(document.Iterations);
            var cliMs = PerformanceScore.CliMs(document.Iterations);
            var sPerf = PerformanceScore.SPerf(genMs, cliMs);
            var quality = QualityScore.SQuality(sFunc, sArch, sPerf);
            return combination.Row(
                document.Outcome,
                document.Iterations.Count,
                document.Tokens.Input,
                document.Tokens.Output,
                document.CostUsd?.ToString(CultureInfo.InvariantCulture) ?? string.Empty,
                document.DurationMs,
                document.Resources.Count,
                last?.BlockingIssues ?? 0,
                last?.AdvisoryIssues ?? 0,
                intentMet,
                missingGroups,
                FunctionalScore.Format(sFunc),
                FunctionalScore.Format(sArch),
                FunctionalScore.Format(sTrivy),
                genMs.ToString(CultureInfo.InvariantCulture),
                cliMs.ToString(CultureInfo.InvariantCulture),
                FunctionalScore.Format(sPerf),
                FunctionalScore.Format(quality),
                FunctionalScore.Format(QualityScore.Efficiency(quality, document.CostUsd)),
                document.Error ?? string.Empty);
        }
        catch (JsonException)
        {
            return combination.ErrorRow("run.json could not be read.");
        }
    }

    private static (string Met, string Missing) IntentColumns(IReadOnlyList<IntentCheck>? expect, IntentSource source)
    {
        if (expect is null || expect.Count == 0)
        {
            return (string.Empty, string.Empty);
        }

        var missing = new List<string>();
        foreach (var check in expect)
        {
            if (!check.IsMet(source))
            {
                missing.Add(check.Label);
            }
        }

        return (missing.Count == 0 ? "true" : "false", string.Join('|', missing));
    }

    private sealed record Combination(
        BenchmarkTask Task,
        string Profile,
        BenchmarkModel Model,
        string Temperature,
        string Security,
        int? MaxRepairIterations,
        int TimeoutMinutes,
        int Repeat,
        string Root,
        string? Endpoint,
        int? MaxTotalTokens,
        bool Verbose,
        string ToolVersion)
    {
        public string Directory => Path.Combine(
            Root,
            Task.Id,
            Profile,
            ModelFolder(),
            Temperature,
            Security,
            MaxRepairIterations?.ToString(CultureInfo.InvariantCulture) ?? "default",
            Repeat.ToString(CultureInfo.InvariantCulture));

        public GenerateRequest Request()
        {
            return new GenerateRequest(
                Task.Prompt,
                Profile,
                Directory,
                Model.Strong,
                Model.Cheap,
                Endpoint,
                MaxRepairIterations,
                MaxTotalTokens,
                true,
                Verbose,
                Security,
                ToolVersion,
                Temperature);
        }

        public IReadOnlyList<string> Row(
            string outcome,
            int iterations,
            int inputTokens,
            int outputTokens,
            string cost,
            long duration,
            int resources,
            int blocking,
            int advisory,
            string intentMet,
            string missingGroups,
            string sFunc,
            string sArch,
            string sTrivy,
            string tGenMs,
            string tCliMs,
            string sPerf,
            string sQuality,
            string efficiency,
            string error = "")
        {
            var cheap = string.IsNullOrWhiteSpace(Model.Cheap) ? Model.Strong : Model.Cheap;
            return
            [
                Task.Prompt,
                Task.Id,
                Profile,
                Model.Strong,
                cheap,
                Temperature,
                Security,
                MaxRepairIterations?.ToString(CultureInfo.InvariantCulture) ?? string.Empty,
                Repeat.ToString(CultureInfo.InvariantCulture),
                outcome,
                iterations.ToString(CultureInfo.InvariantCulture),
                inputTokens.ToString(CultureInfo.InvariantCulture),
                outputTokens.ToString(CultureInfo.InvariantCulture),
                cost,
                duration.ToString(CultureInfo.InvariantCulture),
                resources.ToString(CultureInfo.InvariantCulture),
                blocking.ToString(CultureInfo.InvariantCulture),
                advisory.ToString(CultureInfo.InvariantCulture),
                intentMet,
                missingGroups,
                sFunc,
                sArch,
                sTrivy,
                tGenMs,
                tCliMs,
                sPerf,
                sQuality,
                efficiency,
                error,
            ];
        }

        public IReadOnlyList<string> ErrorRow(string message)
        {
            return Row("Error", 0, 0, 0, string.Empty, 0, 0, 0, 0, string.Empty, string.Empty, string.Empty, string.Empty, string.Empty, "0", "0", string.Empty, string.Empty, string.Empty, message);
        }

        private string ModelFolder()
        {
            var strong = Sanitize(Model.Strong);
            if (string.IsNullOrWhiteSpace(Model.Cheap) || Model.Cheap == Model.Strong)
            {
                return strong;
            }

            return strong + "--" + Sanitize(Model.Cheap);
        }

        private static string Sanitize(string value)
        {
            var builder = new System.Text.StringBuilder(value.Length);
            foreach (var character in value)
            {
                builder.Append(Array.IndexOf(Path.GetInvalidFileNameChars(), character) >= 0 ? '-' : character);
            }

            var text = builder.ToString().Trim();
            return string.IsNullOrEmpty(text) ? "model" : text;
        }
    }
}
