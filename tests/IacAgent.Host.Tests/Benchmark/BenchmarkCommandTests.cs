using IacAgent.Cli;
using IacAgent.Core;
using IacAgent.Host;
using IacAgent.Host.Benchmark;
using IacAgent.Host.Configuration;
using IacAgent.Host.Pipeline;

using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;

namespace IacAgent.Host.Tests.Benchmark;

public sealed class BenchmarkCommandTests
{
    private const string Suite = """
        {
          "name": "tiny",
          "repeat": 2,
          "profiles": ["solo"],
          "models": [{ "strong": "org/model", "cheap": "org/cheap" }],
          "temperatures": [0],
          "security": ["baseline"],
          "tasks": [{ "id": "hello", "prompt": "hello", "budget": 10 }]
        }
        """;

    [Fact]
    public async Task RunAsync_TwoRepeats_WritesOneRowPerRun()
    {
        try
        {
            var agent = new FileAgent();
            var requests = new List<GenerateRequest>();
            var root = await BenchmarkCommand.RunAsync(Suite, null, null, null, false, "test", (request, budget, token) =>
            {
                requests.Add(request);
                Assert.Equal(10m, budget);
                return Pipeline(agent).RunAsync(request, token);
            }, CancellationToken.None);

            var lines = ReadCsv(root);
            Assert.Equal(3, lines.Length);
            Assert.Equal(2, requests.Count);
            Assert.True(requests.TrueForAll(request => request.AutoApprove));
            Assert.Contains("org-model--org-cheap", requests[0].OutputDirectory, StringComparison.Ordinal);
            Assert.Equal("hello", Field(lines, 1, "prompt"));
            Assert.Equal("Succeeded", Field(lines, 1, "outcome"));
            Assert.Equal("Succeeded", Field(lines, 2, "outcome"));
            Assert.Equal(string.Empty, Field(lines, 1, "maxRetries"));
        }
        finally
        {
            DeleteBench();
        }
    }

    [Fact]
    public async Task RunAsync_Resume_SkipsExistingRunJson()
    {
        var agent = new FileAgent();
        try
        {
            var root = await BenchmarkCommand.RunAsync(Suite, null, null, null, false, "test", (request, _, token) => Pipeline(agent).RunAsync(request, token), CancellationToken.None);
            var repeatTwo = Directory.GetDirectories(root, "2", SearchOption.AllDirectories).Single();
            Directory.Delete(repeatTwo, true);
            var calls = agent.Calls;

            await BenchmarkCommand.RunAsync(Suite, root, null, null, false, "test", (request, _, token) => Pipeline(agent).RunAsync(request, token), CancellationToken.None);

            Assert.Equal(calls + 1, agent.Calls);
            Assert.Equal(3, ReadCsv(root).Length);
        }
        finally
        {
            DeleteBench();
        }
    }

    [Fact]
    public async Task RunAsync_ResumeWithChangedPrompt_DoesNotReuseTheOldRow()
    {
        var agent = new FileAgent();
        try
        {
            var root = await BenchmarkCommand.RunAsync(Suite, null, null, null, false, "test", (request, _, token) => Pipeline(agent).RunAsync(request, token), CancellationToken.None);
            foreach (var runJson in Directory.GetFiles(root, "run.json", SearchOption.AllDirectories))
            {
                var text = File.ReadAllText(runJson).Replace("\"input\":", "\"input\":424242,\"ignoredInput\":", StringComparison.Ordinal);
                File.WriteAllText(runJson, text.Replace("\"prompt\": \"hello\"", "\"prompt\": \"old\"", StringComparison.Ordinal));
            }

            var calls = agent.Calls;
            var changed = Suite.Replace("\"prompt\": \"hello\"", "\"prompt\": \"goodbye\"", StringComparison.Ordinal);
            await BenchmarkCommand.RunAsync(changed, root, null, null, false, "test", (request, _, token) => Pipeline(agent).RunAsync(request, token), CancellationToken.None);
            var lines = ReadCsv(root);

            Assert.Equal(calls + 2, agent.Calls);
            Assert.Equal("goodbye", Field(lines, 1, "prompt"));
            Assert.DoesNotContain("424242", lines[1], StringComparison.Ordinal);
        }
        finally
        {
            DeleteBench();
        }
    }

    [Fact]
    public async Task RunAsync_RunThrowsBeforeRunJson_RecordsTheMessage()
    {
        const string message = "The benchmark host could not be created.";
        var suite = Suite.Replace("\"repeat\": 2", "\"repeat\": 1", StringComparison.Ordinal);
        var scanner = new ScriptedScanner();
        try
        {
            var root = await BenchmarkCommand.RunAsync(
                suite,
                null,
                null,
                null,
                false,
                "test",
                (_, _, _) => throw new InvalidOperationException(message),
                CancellationToken.None,
                scanner);
            var lines = ReadCsv(root);

            Assert.Equal("Error", Field(lines, 1, "outcome"));
            Assert.EndsWith(message, lines[1], StringComparison.Ordinal);
            Assert.Contains(message, File.ReadAllText(Path.Combine(root, "bench.log")), StringComparison.Ordinal);
            Assert.False(Directory.GetFiles(root, "run.json", SearchOption.AllDirectories).Any());

            // Every score column is empty for this row, so running three tools over it is pure waste.
            Assert.Empty(scanner.Tools);
        }
        finally
        {
            DeleteBench();
        }
    }

    [Fact]
    public async Task RunAsync_RunJsonHasError_CopiesItToTheCsv()
    {
        try
        {
            var root = await BenchmarkCommand.RunAsync(
                Suite,
                null,
                null,
                null,
                false,
                "test",
                (request, _, token) => Pipeline(new ThrowingThenFileAgent()).RunAsync(request, token),
                CancellationToken.None);
            var lines = ReadCsv(root);

            Assert.Equal("Error", Field(lines, 1, "outcome"));
            Assert.EndsWith("boom", lines[1], StringComparison.Ordinal);
        }
        finally
        {
            DeleteBench();
        }
    }

    [Fact]
    public async Task RunAsync_RunThrows_ContinuesAndRecordsTheRow()
    {
        var agent = new ThrowingThenFileAgent();
        try
        {
            var root = await BenchmarkCommand.RunAsync(Suite, null, null, null, false, "test", (request, _, token) => Pipeline(agent).RunAsync(request, token), CancellationToken.None);
            var lines = ReadCsv(root);

            Assert.Equal("Error", Field(lines, 1, "outcome"));
            Assert.Equal("Succeeded", Field(lines, 2, "outcome"));
        }
        finally
        {
            DeleteBench();
        }
    }

    [Fact]
    public async Task RunAsync_MaxRetries_AddsACombinationAndColumn()
    {
        const string suite = """
            {
              "name": "retries",
              "repeat": 1,
              "profiles": ["solo"],
              "models": [{ "strong": "m" }],
              "temperatures": [0],
              "security": ["baseline"],
              "maxRetries": [0, 3],
              "tasks": [{ "id": "hello", "prompt": "hello" }]
            }
            """;
        var requests = new List<GenerateRequest>();
        try
        {
            var root = await BenchmarkCommand.RunAsync(
                suite,
                null,
                null,
                null,
                false,
                "test",
                (request, _, token) =>
                {
                    requests.Add(request);
                    return Pipeline(new ContentAgent("ok\n")).RunAsync(request, token);
                },
                CancellationToken.None);
            var lines = ReadCsv(root);

            Assert.Equal(3, lines.Length);
            Assert.Equal([0, 3], requests.Select(request => request.MaxRepairIterations).ToArray());
            Assert.EndsWith(Path.Combine("baseline", "0", "1"), requests[0].OutputDirectory, StringComparison.Ordinal);
            Assert.EndsWith(Path.Combine("baseline", "3", "1"), requests[1].OutputDirectory, StringComparison.Ordinal);
            Assert.Equal("0", Field(lines, 1, "maxRetries"));
            Assert.Equal("3", Field(lines, 2, "maxRetries"));
        }
        finally
        {
            DeleteBench();
        }
    }

    [Fact]
    public async Task RunAsync_Timeout_WritesCancelledAndContinues()
    {
        const string suite = """
            {
              "name": "timeout",
              "repeat": 2,
              "runTimeoutMinutes": 0,
              "profiles": ["solo"],
              "models": [{ "strong": "m" }],
              "temperatures": [0],
              "security": ["baseline"],
              "tasks": [{ "id": "hello", "prompt": "hello" }]
            }
            """;
        var calls = 0;
        try
        {
            var root = await BenchmarkCommand.RunAsync(
                suite,
                null,
                null,
                null,
                false,
                "test",
                async (request, _, token) =>
                {
                    calls++;
                    if (calls == 1)
                    {
                        await Task.Delay(Timeout.Infinite, token).ConfigureAwait(false);
                    }

                    await Pipeline(new ContentAgent("ok\n")).RunAsync(request, token).ConfigureAwait(false);
                },
                CancellationToken.None);
            var lines = ReadCsv(root);
            var runJson = Directory.GetFiles(root, "run.json", SearchOption.AllDirectories).Select(path => File.ReadAllText(path)).ToArray();

            Assert.Equal(2, calls);
            Assert.Equal(3, lines.Length);
            Assert.Equal("Cancelled", Field(lines, 1, "outcome"));
            Assert.Equal("Cancelled", Field(lines, 2, "outcome"));
            Assert.Contains(runJson, json => json.Contains("\"outcome\": \"Cancelled\"", StringComparison.Ordinal) && json.Contains("timed out after 0 minutes", StringComparison.Ordinal));
        }
        finally
        {
            DeleteBench();
        }
    }

    [Fact]
    public async Task RunAsync_ExpectMet_RecordsTrue()
    {
        const string content = """
            resource "aws_lambda_function" "hello" {}
            resource "aws_apigatewayv2_api" "http" {}
            """;
        var fields = await IntentRow("intent-met", content, withExpect: true);

        Assert.Equal("hello", fields["prompt"]);
        Assert.Equal("true", fields["intentMet"]);
        Assert.Equal(string.Empty, fields["missingGroups"]);
        Assert.Equal("0", fields["sFunc"]);
        Assert.Equal(string.Empty, fields["sArch"]);
        Assert.Equal(string.Empty, fields["sTrivy"]);
    }

    [Fact]
    public async Task RunAsync_ExpectNotMet_RecordsTheMissingGroups()
    {
        const string content = """
            resource "aws_s3_bucket" "logs" {}
            """;
        var fields = await IntentRow("intent-miss", content, withExpect: true);

        Assert.Equal("false", fields["intentMet"]);
        Assert.Equal("aws_lambda_function|aws_apigatewayv2_api,aws_api_gateway_rest_api", fields["missingGroups"]);
        Assert.Equal("0", fields["sFunc"]);
    }

    [Fact]
    public async Task RunAsync_ExpectAttribute_ReadsTheGeneratedFile()
    {
        const string suite = """
            {
              "name": "attr",
              "repeat": 1,
              "profiles": ["solo"],
              "models": [{ "strong": "m" }],
              "temperatures": [0],
              "security": ["baseline"],
              "tasks": [{ "id": "hello", "prompt": "hello", "expect": [{ "types": ["aws_lambda_function"], "attr": { "runtime": "python3.*" } }] }]
            }
            """;
        const string content = """
            resource "aws_lambda_function" "hello" {
              runtime = "nodejs20.x"
            }
            """;
        try
        {
            var root = await BenchmarkCommand.RunAsync(
                suite,
                null,
                null,
                null,
                false,
                "test",
                (request, _, token) => Pipeline(new ContentAgent(content), new NamedPassingGate("validate")).RunAsync(request, token),
                CancellationToken.None);
            var fields = Row(ReadCsv(root));

            Assert.Equal("false", fields["intentMet"]);
            Assert.Equal("aws_lambda_function[runtime=python3.*]", fields["missingGroups"]);
            Assert.Equal("0", fields["sFunc"]);
        }
        finally
        {
            DeleteBench();
        }
    }

    [Fact]
    public async Task RunAsync_NoExpect_LeavesIntentColumnsEmpty()
    {
        var fields = await IntentRow("intent-none", "ok\n", withExpect: false);

        Assert.Equal(string.Empty, fields["intentMet"]);
        Assert.Equal(string.Empty, fields["missingGroups"]);
        Assert.Equal(string.Empty, fields["sFunc"]);
    }

    [Fact]
    public async Task RunAsync_ValidatePassedAndOneOfTwoGroups_WritesTheProduct()
    {
        const string suite = """
            {
              "name": "score",
              "repeat": 1,
              "profiles": ["solo"],
              "models": [{ "strong": "m" }],
              "temperatures": [0],
              "security": ["baseline"],
              "tasks": [{ "id": "hello", "prompt": "say hello, please", "expect": [["aws_lambda_function"], ["aws_s3_bucket"]] }]
            }
            """;
        const string content = """
            resource "aws_lambda_function" "hello" {}
            """;
        try
        {
            var root = await BenchmarkCommand.RunAsync(
                suite,
                null,
                null,
                null,
                false,
                "test",
                (request, _, token) => Pipeline(new ContentAgent(content), new NamedPassingGate("validate")).RunAsync(request, token),
                CancellationToken.None);
            var fields = Row(ReadCsv(root));

            Assert.Equal("say hello, please", fields["prompt"]);
            Assert.Equal("0.5", fields["sFunc"]);
            Assert.Equal(string.Empty, fields["sArch"]);
            Assert.Equal(string.Empty, fields["sTrivy"]);
        }
        finally
        {
            DeleteBench();
        }
    }

    /// <summary>
    /// A rejected run has an outcome, not a quality. Scoring it 0 put "did not work" on the same
    /// scale as "worked badly", so a mean over repeats mixed the two.
    /// </summary>
    [Fact]
    public async Task RunAsync_GateFailed_LeavesQualityAndEfficiencyEmpty()
    {
        const string suite = """
            {
              "name": "rejected",
              "repeat": 1,
              "profiles": ["solo"],
              "models": [{ "strong": "m" }],
              "temperatures": [0],
              "security": ["baseline"],
              "tasks": [{ "id": "hello", "prompt": "hello", "expect": [["aws_lambda_function"]] }]
            }
            """;
        try
        {
            var root = await BenchmarkCommand.RunAsync(
                suite,
                null,
                null,
                null,
                false,
                "test",
                (request, _, token) => Pipeline(new ContentAgent("resource \"aws_lambda_function\" \"hello\" {}\n"), new NamedFailingGate("validate")).RunAsync(request, token),
                CancellationToken.None,
                new ScriptedScanner());
            var fields = Row(ReadCsv(root));

            Assert.Equal("GateFailed", fields["outcome"]);
            Assert.Equal("0", fields["sFunc"]);
            Assert.Equal("0", fields["sArch"]);
            Assert.Equal(string.Empty, fields["sQuality"]);
            Assert.Equal(string.Empty, fields["e"]);
        }
        finally
        {
            DeleteBench();
        }
    }

    /// <summary>
    /// Infracost's Terraform parser is what spent three minutes per iteration on the configurations
    /// that did not validate, and pricing one is pointless anyway.
    /// </summary>
    [Fact]
    public async Task RunAsync_ValidateFailed_DoesNotPriceTheDesign()
    {
        const string suite = """
            {
              "name": "nocost",
              "repeat": 1,
              "profiles": ["solo"],
              "models": [{ "strong": "m" }],
              "temperatures": [0],
              "security": ["baseline"],
              "tasks": [{ "id": "hello", "prompt": "hello" }]
            }
            """;
        var scanner = new ScriptedScanner();
        try
        {
            var root = await BenchmarkCommand.RunAsync(
                suite,
                null,
                null,
                null,
                false,
                "test",
                (request, _, token) => Pipeline(new ContentAgent("resource \"aws_s3_bucket\" \"logs\" {}\n"), new NamedFailingGate("validate")).RunAsync(request, token),
                CancellationToken.None,
                scanner);
            var fields = Row(ReadCsv(root));

            Assert.Equal(string.Empty, fields["monthlyFixedUsd"]);
            Assert.DoesNotContain("infracost", scanner.Tools);
            Assert.Contains("checkov", scanner.Tools);
        }
        finally
        {
            DeleteBench();
        }
    }

    [Fact]
    public async Task RunAsync_Scanners_WritesBothArchitectureScores()
    {
        const string suite = """
            {
              "name": "arch",
              "repeat": 1,
              "profiles": ["solo"],
              "models": [{ "strong": "m" }],
              "temperatures": [0],
              "security": ["baseline"],
              "tasks": [{ "id": "hello", "prompt": "hello" }]
            }
            """;
        try
        {
            var root = await BenchmarkCommand.RunAsync(
                suite,
                null,
                null,
                null,
                false,
                "test",
                (request, _, token) => Pipeline(new ContentAgent("resource \"aws_s3_bucket\" \"logs\" {}\n"), new NamedPassingGate("validate")).RunAsync(request, token),
                CancellationToken.None,
                new ScriptedScanner());
            var fields = Row(ReadCsv(root));

            Assert.Equal("0.7", fields["sArch"]);
            Assert.Equal("0.99", fields["sTrivy"]);

            // The counts behind each score, so 0.7 can be read as one critical finding rather than
            // as a pile of nitpicks that happened to reach the cap.
            Assert.Equal("1", fields["ckvCritical"]);
            Assert.Equal("0", fields["ckvHigh"]);
            Assert.Equal("0", fields["ckvMedium"]);
            Assert.Equal("0", fields["ckvLow"]);
            Assert.Equal("0", fields["trivyCritical"]);
            Assert.Equal("0", fields["trivyHigh"]);
            Assert.Equal("0", fields["trivyMedium"]);
            Assert.Equal("1", fields["trivyLow"]);

            // Fixed monthly charges, priced with no usage file.
            Assert.Equal("35.04", fields["monthlyFixedUsd"]);
        }
        finally
        {
            DeleteBench();
        }
    }

    [Fact]
    public async Task RunAsync_RunJsonHasResourcesButOutputIsEmpty_DoesNotZeroV()
    {
        var suite = Suite.Replace("\"repeat\": 2", "\"repeat\": 1", StringComparison.Ordinal);
        try
        {
            var root = await BenchmarkCommand.RunAsync(
                suite,
                null,
                null,
                null,
                false,
                "test",
                (request, _, token) => Pipeline(new ContentAgent("resource \"aws_s3_bucket\" \"logs\" {}\n"), new NamedPassingGate("validate")).RunAsync(request, token),
                CancellationToken.None,
                new EmptyScanner());
            foreach (var file in Directory.GetFiles(root, "*.tf", SearchOption.AllDirectories))
            {
                File.Delete(file);
            }

            await BenchmarkCommand.RunAsync(
                suite,
                root,
                null,
                null,
                false,
                "test",
                (_, _, _) => throw new InvalidOperationException("resume should not run"),
                CancellationToken.None,
                new EmptyScanner());
            var fields = Row(ReadCsv(root));

            Assert.Equal("1", fields["resourceCount"]);
            Assert.Equal("1", fields["sArch"]);
        }
        finally
        {
            DeleteBench();
        }
    }

    [Fact]
    public void Load_TemperatureNone_IsAccepted()
    {
        var suite = BenchmarkSuite.Load("""
            {
              "name": "tiny",
              "repeat": 1,
              "profiles": ["solo"],
              "models": [{ "strong": "m" }],
              "temperatures": ["none"],
              "security": ["baseline"],
              "tasks": [{ "id": "hello", "prompt": "hello" }]
            }
            """);

        Assert.Equal("none", Assert.Single(suite.Temperatures));
    }

    [Fact]
    public void Load_TemperatureOtherString_Throws()
    {
        var error = Assert.Throws<InvalidOperationException>(() => BenchmarkSuite.Load("""
            {
              "name": "tiny",
              "repeat": 1,
              "profiles": ["solo"],
              "models": [{ "strong": "m" }],
              "temperatures": ["high"],
              "security": ["baseline"],
              "tasks": [{ "id": "hello", "prompt": "hello" }]
            }
            """));

        Assert.Contains("temperature", error.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void Load_RepeatZero_Throws()
    {
        var error = Assert.Throws<InvalidOperationException>(() => BenchmarkSuite.Load("""{"name":"tiny","repeat":0}"""));

        Assert.Contains("repeat", error.Message, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Bench_MissingSuite_ReturnsConfigError()
    {
        var code = await Application.RunAsync(["bench", "--suite", Path.Combine(Path.GetTempPath(), "missing-suite.json")]);

        Assert.Equal(ExitCodes.ConfigError, code);
    }

    private static async Task<Dictionary<string, string>> IntentRow(string name, string content, bool withExpect)
    {
        var expect = withExpect
            ? """, "expect": [["aws_lambda_function"], ["aws_apigatewayv2_api", "aws_api_gateway_rest_api"]]"""
            : string.Empty;
        var suite = $$"""
            {
              "name": "{{name}}",
              "repeat": 1,
              "profiles": ["solo"],
              "models": [{ "strong": "m" }],
              "temperatures": [0],
              "security": ["baseline"],
              "tasks": [{ "id": "hello", "prompt": "hello"{{expect}} }]
            }
            """;
        try
        {
            var root = await BenchmarkCommand.RunAsync(
                suite,
                null,
                null,
                null,
                false,
                "test",
                (request, _, token) => Pipeline(new ContentAgent(content)).RunAsync(request, token),
                CancellationToken.None);
            var lines = ReadCsv(root);
            Assert.StartsWith("prompt,", lines[0], StringComparison.Ordinal);
            Assert.EndsWith("sPerf,sQuality,e,error", lines[0], StringComparison.Ordinal);
            return Row(lines);
        }
        finally
        {
            DeleteBench();
        }
    }

    /// <summary>One CSV row keyed by its header name, so adding a column does not move every assertion.</summary>
    private static Dictionary<string, string> Row(string[] lines, int index = 1)
    {
        var header = CsvFields(lines[0]);
        var values = CsvFields(lines[index]);
        Assert.Equal(header.Length, values.Length);
        var row = new Dictionary<string, string>(StringComparer.Ordinal);
        for (var column = 0; column < header.Length; column++)
        {
            row[header[column]] = values[column];
        }

        return row;
    }

    private static string[] CsvFields(string line)
    {
        var fields = new List<string>();
        var current = new System.Text.StringBuilder();
        var quoted = false;
        for (var index = 0; index < line.Length; index++)
        {
            var character = line[index];
            if (quoted)
            {
                if (character == '"')
                {
                    quoted = false;
                }
                else
                {
                    current.Append(character);
                }

                continue;
            }

            if (character == '"')
            {
                quoted = true;
            }
            else if (character == ',')
            {
                fields.Add(current.ToString());
                current.Clear();
            }
            else
            {
                current.Append(character);
            }
        }

        fields.Add(current.ToString());
        return fields.ToArray();
    }

    [Fact]
    public async Task RunAsync_Seed_IsOnDiskBeforeTheRun()
    {
        const string suite = """
            {
              "name": "seeded",
              "repeat": 1,
              "profiles": ["solo"],
              "models": [{ "strong": "m" }],
              "temperatures": [0],
              "security": ["baseline"],
              "tasks": [{
                "id": "keep",
                "prompt": "add a queue",
                "seed": [{ "path": "existing.tf", "content": "resource \"aws_s3_bucket\" \"logs\" {}\n" }]
              }]
            }
            """;
        string? seen = null;
        try
        {
            await BenchmarkCommand.RunAsync(suite, null, null, null, false, "test", (request, _, token) =>
            {
                seen = File.ReadAllText(Path.Combine(request.OutputDirectory, "existing.tf"));
                return Pipeline(new FileAgent()).RunAsync(request, token);
            }, CancellationToken.None);

            Assert.Contains("aws_s3_bucket", seen, StringComparison.Ordinal);
        }
        finally
        {
            DeleteBench();
        }
    }

    [Fact]
    public async Task RunAsync_TwoScanners_ShowsTrivyOnOneArmOnly()
    {
        const string suite = """
            {
              "name": "scanners",
              "repeat": 1,
              "profiles": ["solo"],
              "models": [{ "strong": "m" }],
              "temperatures": [0],
              "security": ["baseline"],
              "scanners": ["checkov", "checkov+trivy"],
              "tasks": [{ "id": "hello", "prompt": "hello" }]
            }
            """;
        var requests = new List<GenerateRequest>();
        try
        {
            await BenchmarkCommand.RunAsync(suite, null, null, null, false, "test", (request, _, token) =>
            {
                requests.Add(request);
                return Pipeline(new FileAgent()).RunAsync(request, token);
            }, CancellationToken.None);

            Assert.Equal(2, requests.Count);
            Assert.Equal(1, requests.Count(request => request.RevealTrivy));
            Assert.Contains("checkov+trivy", requests.Single(request => request.RevealTrivy).OutputDirectory, StringComparison.Ordinal);
            Assert.DoesNotContain("checkov+trivy", requests.Single(request => !request.RevealTrivy).OutputDirectory, StringComparison.Ordinal);
        }
        finally
        {
            DeleteBench();
        }
    }

    private static PipelineRunner Pipeline(IAgent agent, IGate? gate = null)
    {
        var services = new ServiceCollection().BuildServiceProvider();
        return new PipelineRunner(
            new ProfileCatalog([new ScriptedProfile(agent)]),
            [gate ?? new PassingGate()],
            services,
            NullLogger<PipelineRunner>.Instance,
            new IdleRouter(),
            [],
            new QuietProcessRunner(),
            new Pipeline.TestInteraction());
    }

    private static string[] ReadCsv(string root)
    {
        return File.ReadAllLines(Path.Combine(root, "results.csv")).Where(line => line.Length > 0).ToArray();
    }

    /// <summary>
    /// One cell, found by column name rather than position. Adding a column to results.csv used to
    /// break every assertion to its right, which told us nothing about the column that was added.
    /// </summary>
    private static string Field(string[] lines, int row, string column)
    {
        var columns = lines[0].Split(',');
        var index = Array.IndexOf(columns, column);
        Assert.True(index >= 0, $"results.csv has no '{column}' column. It has: {lines[0]}");
        return lines[row].Split(',')[index];
    }

    private static void DeleteBench()
    {
        var bench = Path.Combine(Directory.GetCurrentDirectory(), "bench");
        if (Directory.Exists(bench))
        {
            Directory.Delete(bench, true);
        }
    }

    private sealed class ScriptedProfile(IAgent agent) : IProfileDefinition
    {
        public string Name => "solo";

        public PipelineProfile Build(IServiceProvider services)
        {
            return new PipelineProfile(Name, [agent], new LoopPolicy());
        }
    }

    private sealed class ContentAgent(string content) : IAgent
    {
        public string Name => "solo";

        public AgentRole Role => AgentRole.Developer;

        public Task<AgentResult> RunAsync(AgentContext context, CancellationToken cancellationToken)
        {
            return Task.FromResult(new AgentResult([], Files: [new GeneratedFile("main.tf", content)]));
        }
    }

    private sealed class FileAgent : IAgent
    {
        public int Calls { get; private set; }

        public string Name => "solo";

        public AgentRole Role => AgentRole.Developer;

        public Task<AgentResult> RunAsync(AgentContext context, CancellationToken cancellationToken)
        {
            Calls++;
            return Task.FromResult(new AgentResult([], Files: [new GeneratedFile("main.tf", "ok\n")]));
        }
    }

    private sealed class ThrowingThenFileAgent : IAgent
    {
        private int _calls;

        public string Name => "solo";

        public AgentRole Role => AgentRole.Developer;

        public Task<AgentResult> RunAsync(AgentContext context, CancellationToken cancellationToken)
        {
            _calls++;
            if (_calls == 1)
            {
                throw new InvalidOperationException("boom");
            }

            return Task.FromResult(new AgentResult([], Files: [new GeneratedFile("main.tf", "ok\n")]));
        }
    }

    private sealed class EmptyScanner : IProcessRunner
    {
        public Task<ProcessResult> RunAsync(string fileName, IReadOnlyList<string> arguments, string workingDirectory, CancellationToken cancellationToken)
        {
            var json = fileName == "checkov" ? """{"results":{"failed_checks":[]}}""" : """{"Results":[]}""";
            return Task.FromResult(new ProcessResult(0, json, string.Empty));
        }
    }

    private sealed class ScriptedScanner : IProcessRunner
    {
        public List<string> Tools { get; } = [];

        public Task<ProcessResult> RunAsync(string fileName, IReadOnlyList<string> arguments, string workingDirectory, CancellationToken cancellationToken)
        {
            Tools.Add(fileName);
            var json = fileName switch
            {
                "checkov" => """{"results":{"failed_checks":[{"check_id":"CKV_AWS_62"}]}}""",
                "infracost" => """{"summary":{"total_monthly_cost":"35.04"}}""",
                _ => """{"Results":[{"Misconfigurations":[{"Severity":"LOW","Status":"FAIL"},{"Severity":"HIGH","Status":"PASS"}]}]}""",
            };
            return Task.FromResult(new ProcessResult(1, json, string.Empty));
        }
    }

    private sealed class NamedPassingGate(string name) : IGate
    {
        public string Name => name;

        public int Order => 1;

        public Task<GateResult> CheckAsync(Artifact artifact, CancellationToken cancellationToken)
        {
            return Task.FromResult(new GateResult(Name, true, []));
        }
    }

    private sealed class NamedFailingGate(string name) : IGate
    {
        public string Name => name;

        public int Order => 1;

        public Task<GateResult> CheckAsync(Artifact artifact, CancellationToken cancellationToken)
        {
            return Task.FromResult(new GateResult(Name, false, [new GateIssue("main.tf", 1, "rule", "error", "broken")]));
        }
    }

    private sealed class PassingGate : IGate
    {
        public string Name => "passing";

        public int Order => 1;

        public Task<GateResult> CheckAsync(Artifact artifact, CancellationToken cancellationToken)
        {
            return Task.FromResult(new GateResult(Name, true, []));
        }
    }

    private sealed class IdleRouter : IModelRouter
    {
        public Microsoft.Extensions.AI.IChatClient GetClient(ModelTier tier)
        {
            throw new NotSupportedException();
        }

        public string GetModelId(ModelTier tier)
        {
            return "test-model";
        }

        public Microsoft.Extensions.AI.ChatOptions CreateChatOptions()
        {
            return new Microsoft.Extensions.AI.ChatOptions();
        }

        public decimal? EstimateCostUsd(string modelId, int inputTokens, int outputTokens)
        {
            return null;
        }
    }
}
