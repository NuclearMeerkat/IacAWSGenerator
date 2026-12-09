using System.Globalization;

using IacAgent.Core;
using IacAgent.Host.Configuration;
using IacAgent.Host.Findings;
using IacAgent.Host.Recording;

namespace IacAgent.Host.Benchmark;

/// <summary>One suite combination and the CSV row built from its run.json.</summary>
internal sealed record Combination(
    BenchmarkTask Task,
    BenchmarkArm Arm,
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
    /// <summary>Set when the suite compares more than one scanner, so the runs do not share a folder.</summary>
    public string? ScannerFolder { get; init; }

    /// <summary>True when this combination shows Trivy to the security reviewer.</summary>
    public bool RevealTrivy { get; init; }

    /// <summary>The profile this arm runs.</summary>
    public string Profile => Arm.Profile;

    public string Directory
    {
        get
        {
            var path = Path.Combine(
                Root,
                Task.Id,
                Arm.Name,
                ModelFolder(),
                Temperature,
                Security,
                MaxRepairIterations?.ToString(CultureInfo.InvariantCulture) ?? "default");
            if (ScannerFolder is not null)
            {
                path = Path.Combine(path, ScannerFolder);
            }

            return Path.Combine(path, Repeat.ToString(CultureInfo.InvariantCulture));
        }
    }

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
            Temperature)
        {
            Ungated = Arm.Ungated,
            Tools = Arm.Tools ? ToolPolicy.Default : ToolPolicy.Off,
            RevealTrivy = RevealTrivy,
        };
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
        string firstBlocking,
        string peakBlocking,
        string intentMet,
        string missingGroups,
        string sFunc,
        string sArch,
        string sTrivy,
        string tGenMs,
        string tCliMs,
        string monthlyFixedUsd,
        string monthlyLoadUsd,
        string sPerf,
        string sQuality,
        string efficiency,
        SeverityCounts? checkovCounts = null,
        SeverityCounts? trivyCounts = null,
        string error = "")
    {
        var cheap = string.IsNullOrWhiteSpace(Model.Cheap) ? Model.Strong : Model.Cheap;
        return
        [
            Task.Prompt,
            Task.Id,
            Arm.Name,
            Arm.Profile,
            Arm.Ungated ? "no" : "yes",
            Arm.Tools ? "yes" : "no",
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
            firstBlocking,
            peakBlocking,
            intentMet,
            missingGroups,
            sFunc,
            sArch,
            sTrivy,
            .. Counts(checkovCounts),
            .. Counts(trivyCounts),
            tGenMs,
            tCliMs,
            monthlyFixedUsd,
            Task.Usage.Tier,
            monthlyLoadUsd,
            sPerf,
            sQuality,
            efficiency,
            error,
        ];
    }

    public IReadOnlyList<string> ErrorRow(string message)
    {
        return Row("Error", 0, 0, 0, string.Empty, 0, 0, 0, 0, string.Empty, string.Empty, string.Empty, string.Empty, string.Empty, string.Empty, string.Empty, "0", "0", string.Empty, string.Empty, string.Empty, string.Empty, string.Empty, error: message);
    }

    /// <summary>
    /// The four grades behind one scanner's score, so a reader can tell 30 nitpicks from one real
    /// hole. These are rule instances, not distinct fixes: one absent public-access block appears as
    /// four high findings. Empty cells when the scanner did not run.
    /// </summary>
    private static IEnumerable<string> Counts(SeverityCounts? counts)
    {
        if (counts is null)
        {
            return [string.Empty, string.Empty, string.Empty, string.Empty];
        }

        return
        [
            counts.Value.Critical.ToString(CultureInfo.InvariantCulture),
            counts.Value.High.ToString(CultureInfo.InvariantCulture),
            counts.Value.Medium.ToString(CultureInfo.InvariantCulture),
            counts.Value.Low.ToString(CultureInfo.InvariantCulture),
        ];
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

/// <summary>Turns one finished run into a results.csv row.</summary>
internal static class BenchmarkRow
{
    public static IReadOnlyList<string> Read(Combination combination, RunDocument document, ScanResults scores)
    {
        var last = document.Iterations.Count == 0 ? null : document.Iterations[^1];
        var source = GeneratedTerraform.Read(combination.Directory);
        var (intentMet, missingGroups) = IntentColumns(combination.Task.Expect, source);
        var vGate = FunctionalScore.VGate(last?.Gates, document.Resources.Count);
        var sFunc = FunctionalScore.SFunc(vGate, FunctionalScore.SIntent(combination.Task.Expect, source));
        var sArch = ArchitectureScore.SArch(vGate, scores.Checkov);
        var sTrivy = ArchitectureScore.SArch(vGate, scores.Trivy);
        var genMs = PerformanceScore.GenMs(document.Iterations);
        var cliMs = PerformanceScore.CliMs(document.Iterations);
        var sPerf = PerformanceScore.SPerf(genMs, cliMs);

        // A rejected run has an outcome, not a quality. Scoring it 0 put "did not work" on the
        // same scale as "worked badly", which makes a mean over repeats meaningless.
        //
        // An ungated arm is never rejected, so the same reasoning now keys off vGate as well: a run
        // that emitted a configuration validate rejects has no quality either, and leaving it empty
        // keeps a mean over one arm comparable with a mean over another. Pass rate is the statistic
        // that carries those runs, in every arm.
        var finished = string.Equals(document.Outcome, nameof(RunOutcome.Succeeded), StringComparison.Ordinal)
            || string.Equals(document.Outcome, nameof(RunOutcome.Emitted), StringComparison.Ordinal);
        var quality = finished && vGate == 1 ? QualityScore.SQuality(sFunc, sArch) : null;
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
            Number(RepairChurn.FirstBlocking(document.Iterations)),
            Number(RepairChurn.PeakBlocking(document.Iterations)),
            intentMet,
            missingGroups,
            FunctionalScore.Format(sFunc),
            FunctionalScore.Format(sArch),
            FunctionalScore.Format(sTrivy),
            genMs.ToString(CultureInfo.InvariantCulture),
            cliMs.ToString(CultureInfo.InvariantCulture),
            scores.MonthlyFixedUsd?.ToString(CultureInfo.InvariantCulture) ?? string.Empty,
            scores.MonthlyLoadUsd?.ToString(CultureInfo.InvariantCulture) ?? string.Empty,
            FunctionalScore.Format(sPerf),
            FunctionalScore.Format(quality),
            FunctionalScore.Format(QualityScore.Efficiency(quality, document.CostUsd)),
            scores.Checkov,
            scores.Trivy,
                document.Error ?? string.Empty);
    }

    private static string Number(int? value)
    {
        return value?.ToString(CultureInfo.InvariantCulture) ?? string.Empty;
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
}
