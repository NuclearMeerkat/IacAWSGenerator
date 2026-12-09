using System.Globalization;
using System.Text.Json;

using IacAgent.Core;

namespace IacAgent.Host.Benchmark;

internal sealed record BenchmarkModel(string Strong, string? Cheap);

/// <summary>
/// One arm of the comparison: a profile plus how much machinery wraps it.
/// </summary>
/// <remarks>
/// Profiles alone differ only in agent count, with the gates, the repair loop and the ownership
/// rules held constant, so a table of profiles measures the one thing this project is not about. An
/// arm names the layer instead: one agent with nothing, three agents with nothing, the full pipeline,
/// and the full pipeline without tools. Each adds one layer to the one before.
/// </remarks>
/// <param name="Name">The label, and the folder. Distinct arms over one profile must not collide.</param>
/// <param name="Profile">The registered profile to run.</param>
/// <param name="Ungated">True to run the checkers for the record and accept the first artifact.</param>
/// <param name="Tools">True to let the agents run the checkers themselves while drafting.</param>
internal sealed record BenchmarkArm(string Name, string Profile, bool Ungated, bool Tools);

internal sealed record BenchmarkTask(string Id, string Prompt, decimal? Budget, IReadOnlyList<IntentCheck>? Expect)
{
    /// <summary>Terraform already in the directory when the run starts. Empty for a greenfield task.</summary>
    public IReadOnlyList<GeneratedFile> Seed { get; init; } = [];

    /// <summary>
    /// The load the task's author read from the prompt, which the benchmark prices every arm at. Not
    /// the model's guess: solo has no orchestrator to make one, and a score that moves with the guess
    /// would compare guesses rather than designs.
    /// </summary>
    public UsageLoad Usage { get; init; } = UsageLoad.Small;
}

internal sealed record BenchmarkSuite(
    string Name,
    int Repeat,
    IReadOnlyList<BenchmarkArm> Arms,
    IReadOnlyList<BenchmarkModel> Models,
    IReadOnlyList<string> Temperatures,
    IReadOnlyList<string> Security,
    IReadOnlyList<int?> MaxRetries,
    int RunTimeoutMinutes,
    IReadOnlyList<BenchmarkTask> Tasks,
    IReadOnlyList<string> Scanners)
{
    public static BenchmarkSuite Load(string json)
    {
        ArgumentNullException.ThrowIfNull(json);
        JsonDocument document;
        try
        {
            document = JsonDocument.Parse(json);
        }
        catch (JsonException exception)
        {
            throw new InvalidOperationException("The suite file is not JSON.", exception);
        }

        using (document)
        {
            if (document.RootElement.ValueKind != JsonValueKind.Object)
            {
                throw new InvalidOperationException("The suite file must be a JSON object.");
            }

            return new BenchmarkSuite(
                ReadName(document.RootElement),
                ReadRepeat(document.RootElement),
                ReadArms(document.RootElement),
                ReadModels(document.RootElement),
                ReadTemperatures(document.RootElement),
                ReadSecurity(document.RootElement),
                ReadMaxRetries(document.RootElement),
                ReadTimeout(document.RootElement),
                ReadTasks(document.RootElement),
                ReadScanners(document.RootElement));
        }
    }

    /// <summary>
    /// Reads the arms, or builds one per profile for a suite written before arms existed.
    /// </summary>
    private static IReadOnlyList<BenchmarkArm> ReadArms(JsonElement root)
    {
        if (!root.TryGetProperty("arms", out var arms) || arms.ValueKind != JsonValueKind.Array)
        {
            return ReadStrings(root, "profiles", "A suite needs at least one profile or arm.")
                .Select(profile => new BenchmarkArm(profile, profile, false, false))
                .ToList();
        }

        var read = new List<BenchmarkArm>();
        foreach (var arm in arms.EnumerateArray())
        {
            if (arm.ValueKind != JsonValueKind.Object)
            {
                throw new InvalidOperationException("Each arm must be an object.");
            }

            var profile = ReadString(arm, "profile");
            if (string.IsNullOrWhiteSpace(profile))
            {
                throw new InvalidOperationException("Each arm needs a profile.");
            }

            var name = ReadString(arm, "name");
            name = string.IsNullOrWhiteSpace(name) ? profile : name;
            if (name.IndexOfAny(Path.GetInvalidFileNameChars()) >= 0)
            {
                throw new InvalidOperationException($"The arm name '{name}' cannot be a folder.");
            }

            read.Add(new BenchmarkArm(name, profile, ReadFlag(arm, "ungated"), ReadFlag(arm, "tools")));
        }

        if (read.Count == 0)
        {
            throw new InvalidOperationException("A suite needs at least one arm.");
        }

        if (read.Select(arm => arm.Name).Distinct(StringComparer.OrdinalIgnoreCase).Count() != read.Count)
        {
            throw new InvalidOperationException("Two arms share a name, so their runs would share a folder.");
        }

        return read;
    }

    private static bool ReadFlag(JsonElement element, string name)
    {
        return element.TryGetProperty(name, out var value) && value.ValueKind == JsonValueKind.True;
    }

    private static string ReadName(JsonElement root)
    {
        var name = ReadString(root, "name");
        if (string.IsNullOrWhiteSpace(name) || name.IndexOfAny(['/', '\\', ':']) >= 0)
        {
            throw new InvalidOperationException("The suite needs a name that can be a folder.");
        }

        return name;
    }

    private static int ReadRepeat(JsonElement root)
    {
        if (!root.TryGetProperty("repeat", out var property) || !property.TryGetInt32(out var repeat) || repeat < 1)
        {
            throw new InvalidOperationException("repeat must be at least 1.");
        }

        return repeat;
    }

    private static IReadOnlyList<BenchmarkModel> ReadModels(JsonElement root)
    {
        if (!root.TryGetProperty("models", out var property) || property.ValueKind != JsonValueKind.Array || property.GetArrayLength() == 0)
        {
            throw new InvalidOperationException("A suite needs at least one model.");
        }

        var models = new List<BenchmarkModel>();
        foreach (var item in property.EnumerateArray())
        {
            var strong = ReadString(item, "strong");
            if (string.IsNullOrWhiteSpace(strong))
            {
                throw new InvalidOperationException("Each model needs a strong id.");
            }

            var cheap = ReadString(item, "cheap");
            models.Add(new BenchmarkModel(strong, string.IsNullOrWhiteSpace(cheap) ? null : cheap));
        }

        return models;
    }

    private static IReadOnlyList<string> ReadTemperatures(JsonElement root)
    {
        if (!root.TryGetProperty("temperatures", out var property) || property.ValueKind != JsonValueKind.Array || property.GetArrayLength() == 0)
        {
            throw new InvalidOperationException("A suite needs at least one temperature.");
        }

        var values = new List<string>();
        foreach (var item in property.EnumerateArray())
        {
            if (item.ValueKind == JsonValueKind.String)
            {
                if (item.GetString() != "none")
                {
                    throw new InvalidOperationException("temperature must be a number from 0 to 2, or none.");
                }

                values.Add("none");
                continue;
            }

            if (item.ValueKind != JsonValueKind.Number || !item.TryGetDecimal(out var temperature) || temperature is < 0 or > 2)
            {
                throw new InvalidOperationException("temperature must be a number from 0 to 2, or none.");
            }

            values.Add(temperature.ToString("0.################", CultureInfo.InvariantCulture));
        }

        return values;
    }

    private static IReadOnlyList<string> ReadSecurity(JsonElement root)
    {
        var values = ReadStrings(root, "security", "A suite needs at least one security level.");
        foreach (var value in values)
        {
            if (!value.Equals("baseline", StringComparison.OrdinalIgnoreCase) && !value.Equals("strict", StringComparison.OrdinalIgnoreCase))
            {
                throw new InvalidOperationException("security must be baseline or strict.");
            }
        }

        return values.Select(value => value.ToLowerInvariant()).ToList();
    }

    private static IReadOnlyList<int?> ReadMaxRetries(JsonElement root)
    {
        if (!root.TryGetProperty("maxRetries", out var property))
        {
            return [null];
        }

        if (property.ValueKind != JsonValueKind.Array || property.GetArrayLength() == 0)
        {
            throw new InvalidOperationException("maxRetries must be a list of zero or greater.");
        }

        var values = new List<int?>();
        foreach (var item in property.EnumerateArray())
        {
            if (item.ValueKind != JsonValueKind.Number || !item.TryGetInt32(out var retries) || retries < 0)
            {
                throw new InvalidOperationException("maxRetries must be a list of zero or greater.");
            }

            values.Add(retries);
        }

        return values;
    }

    private static int ReadTimeout(JsonElement root)
    {
        if (!root.TryGetProperty("runTimeoutMinutes", out var property))
        {
            return 15;
        }

        if (property.ValueKind != JsonValueKind.Number || !property.TryGetInt32(out var minutes) || minutes < 0)
        {
            throw new InvalidOperationException("runTimeoutMinutes must be zero or greater.");
        }

        return minutes;
    }

    private static IReadOnlyList<BenchmarkTask> ReadTasks(JsonElement root)
    {
        if (!root.TryGetProperty("tasks", out var property) || property.ValueKind != JsonValueKind.Array || property.GetArrayLength() == 0)
        {
            throw new InvalidOperationException("A suite needs at least one task.");
        }

        var tasks = new List<BenchmarkTask>();
        var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (var item in property.EnumerateArray())
        {
            var id = ReadString(item, "id");
            var prompt = ReadString(item, "prompt");
            if (string.IsNullOrWhiteSpace(id) || id.IndexOfAny(['/', '\\', ':']) >= 0 || string.IsNullOrWhiteSpace(prompt))
            {
                throw new InvalidOperationException("Each task needs an id that can be a folder, and a prompt.");
            }

            if (!seen.Add(id))
            {
                throw new InvalidOperationException($"Task id '{id}' is used more than once.");
            }

            decimal? budget = null;
            if (item.TryGetProperty("budget", out var budgetProperty))
            {
                if (budgetProperty.ValueKind != JsonValueKind.Number || !budgetProperty.TryGetDecimal(out var parsed) || parsed < 0)
                {
                    throw new InvalidOperationException($"Task '{id}' has a budget that is not zero or greater.");
                }

                budget = parsed;
            }

            tasks.Add(new BenchmarkTask(id, prompt, budget, IntentExpect.Read(item, id)) { Seed = ReadSeed(item, id), Usage = ReadUsage(item, id) });
        }

        return tasks;
    }

    private static UsageLoad ReadUsage(JsonElement item, string id)
    {
        if (!item.TryGetProperty("usage", out var usage))
        {
            return UsageLoad.Small;
        }

        var tier = usage.ValueKind == JsonValueKind.String ? UsageLoad.FromTier(usage.GetString()) : null;
        return tier ?? throw new InvalidOperationException($"Task '{id}' usage must be internal, small, or busy.");
    }

    private static IReadOnlyList<string> ReadScanners(JsonElement root)
    {
        if (!root.TryGetProperty("scanners", out _))
        {
            return ["checkov"];
        }

        var values = ReadStrings(root, "scanners", "scanners must be a list of checkov or checkov+trivy.");
        foreach (var value in values)
        {
            if (value is not ("checkov" or "checkov+trivy"))
            {
                throw new InvalidOperationException("scanners must be checkov or checkov+trivy.");
            }
        }

        return values;
    }

    private static IReadOnlyList<GeneratedFile> ReadSeed(JsonElement item, string id)
    {
        if (!item.TryGetProperty("seed", out var seed))
        {
            return [];
        }

        if (seed.ValueKind != JsonValueKind.Array)
        {
            throw new InvalidOperationException($"Task '{id}' has a seed that is not a list of files.");
        }

        var files = new List<GeneratedFile>();
        foreach (var file in seed.EnumerateArray())
        {
            var path = ReadString(file, "path");
            var content = file.TryGetProperty("content", out var body) && body.ValueKind == JsonValueKind.String ? body.GetString() : null;
            if (string.IsNullOrWhiteSpace(path) || content is null || path.Contains("..", StringComparison.Ordinal) || Path.IsPathRooted(path))
            {
                throw new InvalidOperationException($"Task '{id}' has a seed file the suite cannot place.");
            }

            files.Add(new GeneratedFile(path.Replace('\\', '/'), content));
        }

        return files;
    }

    private static IReadOnlyList<string> ReadStrings(JsonElement root, string name, string error)
    {
        if (!root.TryGetProperty(name, out var property) || property.ValueKind != JsonValueKind.Array || property.GetArrayLength() == 0)
        {
            throw new InvalidOperationException(error);
        }

        var values = new List<string>();
        foreach (var item in property.EnumerateArray())
        {
            var text = item.ValueKind == JsonValueKind.String ? item.GetString() : null;
            if (string.IsNullOrWhiteSpace(text))
            {
                throw new InvalidOperationException(error);
            }

            values.Add(text);
        }

        return values;
    }

    private static string? ReadString(JsonElement element, string name)
    {
        if (!element.TryGetProperty(name, out var property) || property.ValueKind != JsonValueKind.String)
        {
            return null;
        }

        return property.GetString();
    }
}
