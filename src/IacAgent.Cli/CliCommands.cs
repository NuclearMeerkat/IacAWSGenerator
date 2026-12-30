using System.CommandLine;

using IacAgent.Host.Configuration;

namespace IacAgent.Cli;

internal static class CliCommands
{
    public static RootCommand Create(
        Func<ParseResult, CancellationToken, Task<int>> generate,
        Func<ParseResult, CancellationToken, Task<int>> doctor,
        Func<ParseResult, CancellationToken, Task<int>> review,
        Func<ParseResult, CancellationToken, Task<int>> bench,
        Func<ParseResult, CancellationToken, Task<int>> init,
        Func<ParseResult, CancellationToken, Task<int>> analyse)
    {
        var root = new RootCommand("Generate AWS Terraform from a prompt. Agents propose code. Gates accept it.");
        root.Subcommands.Add(CreateGenerate(generate));
        root.Subcommands.Add(CreateInit(init));
        root.Subcommands.Add(CreateAnalyse(analyse));
        root.Subcommands.Add(CreateDoctor(doctor));
        root.Subcommands.Add(CreateReview(review));
        root.Subcommands.Add(CreateBench(bench));
        return root;
    }

    public static (string Directory, bool Reset, bool AutoApprove) ReadInit(ParseResult parseResult)
    {
        var command = (Command)parseResult.CommandResult.Command;
        return (
            ReadString(parseResult, Find<string>(command, "--out")) ?? ".",
            ReadBool(parseResult, Find<bool>(command, "--reset")) ?? false,
            ReadBool(parseResult, Find<bool>(command, "--auto-approve")) ?? false);
    }

    public static SettingsOverlay ReadGenerate(ParseResult parseResult)
    {
        var command = (Command)parseResult.CommandResult.Command;
        return new SettingsOverlay
        {
            Profile = ReadString(parseResult, Find<string>(command, "--profile")),
            OutputDirectory = ReadString(parseResult, Find<string>(command, "--out")),
            ModelStrong = ReadString(parseResult, Find<string>(command, "--model-strong")),
            ModelCheap = ReadString(parseResult, Find<string>(command, "--model-cheap")),
            Endpoint = ReadString(parseResult, Find<string>(command, "--endpoint")),
            MaxRepairIterations = ReadInt(parseResult, Find<int>(command, "--max-retries")),
            MaxTotalTokens = ReadInt(parseResult, Find<int>(command, "--max-tokens")),
            Security = ReadString(parseResult, Find<string>(command, "--security")),
            Temperature = ReadString(parseResult, Find<string>(command, "--temperature")),
            AutoApprove = ReadBool(parseResult, Find<bool>(command, "--auto-approve")),
            Verbose = ReadBool(parseResult, Find<bool>(command, "--verbose")),
            Budget = ReadString(parseResult, Find<string>(command, "--budget")),
            Tools = ReadBool(parseResult, Find<bool>(command, "--tools")),
            Ungated = ReadBool(parseResult, Find<bool>(command, "--ungated")),
        };
    }

    public static SettingsOverlay ReadDoctor(ParseResult parseResult)
    {
        var command = (Command)parseResult.CommandResult.Command;
        return new SettingsOverlay
        {
            Endpoint = ReadString(parseResult, Find<string>(command, "--endpoint")),
            Verbose = ReadBool(parseResult, Find<bool>(command, "--verbose")),
        };
    }

    public static SettingsOverlay ReadReview(ParseResult parseResult)
    {
        var command = (Command)parseResult.CommandResult.Command;
        return new SettingsOverlay
        {
            ModelCheap = ReadString(parseResult, Find<string>(command, "--model-cheap")),
            Endpoint = ReadString(parseResult, Find<string>(command, "--endpoint")),
            Verbose = ReadBool(parseResult, Find<bool>(command, "--verbose")),
        };
    }

    public static (string? Plan, string? Source) ReadReviewPaths(ParseResult parseResult)
    {
        var command = (Command)parseResult.CommandResult.Command;
        return (parseResult.GetValue(Find<string>(command, "--plan")), ReadString(parseResult, Find<string>(command, "--source")));
    }

    public static (string? Suite, string? Resume, string? Endpoint) ReadBench(ParseResult parseResult)
    {
        var command = (Command)parseResult.CommandResult.Command;
        return (
            ReadString(parseResult, Find<string>(command, "--suite")),
            ReadString(parseResult, Find<string>(command, "--resume")),
            ReadString(parseResult, Find<string>(command, "--endpoint")));
    }

    public static string ReadPrompt(ParseResult parseResult)
    {
        var command = (Command)parseResult.CommandResult.Command;
        var argument = command.Arguments.OfType<Argument<string>>().Single();
        return parseResult.GetValue(argument) ?? string.Empty;
    }

    /// <summary>The finding id to act on, or null for an ordinary prompt.</summary>
    public static string? ReadFix(ParseResult parseResult)
    {
        var command = (Command)parseResult.CommandResult.Command;
        return ReadString(parseResult, Find<string>(command, "--fix"));
    }

    private static Command CreateGenerate(Func<ParseResult, CancellationToken, Task<int>> generate)
    {
        var command = new Command("generate", "Run a profile, the gates, and write run.json.");
        command.Arguments.Add(new Argument<string>("prompt") { Description = "What to generate. Omit it when using --fix.", Arity = ArgumentArity.ZeroOrOne });
        command.Options.Add(new Option<string>("--fix") { Description = "Act on a finding id from the last analyse, such as F2." });
        command.Options.Add(new Option<string>("--profile") { Description = $"Profile name. Defaults to {RunSettings.DefaultProfile}." });
        command.Options.Add(new Option<string>("--out") { Description = "Output directory. Defaults to ./out." });
        command.Options.Add(new Option<string>("--model-strong") { Description = $"Strong-tier model id. Defaults to {RunSettings.DefaultModel} on OpenRouter." });
        command.Options.Add(new Option<string>("--model-cheap") { Description = "Cheap-tier model id." });
        command.Options.Add(new Option<string>("--endpoint") { Description = "Local model server. Omit this to use OpenRouter." });
        command.Options.Add(new Option<int>("--max-retries") { Description = "Repair limit. Uses the profile value when omitted." });
        command.Options.Add(new Option<int>("--max-tokens") { Description = "Token limit for the run. Uses the profile value when omitted." });
        command.Options.Add(new Option<string>("--security") { Description = "Checkov policy: baseline or strict. Defaults to baseline." });
        command.Options.Add(new Option<string>("--temperature") { Description = $"Model temperature from 0 to 2, or none. Defaults to {RunSettings.DefaultTemperature}." });
        command.Options.Add(new Option<string>("--budget") { Description = "Maximum estimated cost in USD per month." });
        command.Options.Add(new Option<bool>("--auto-approve") { Description = "Skip interactive questions." });
        command.Options.Add(new Option<bool>("--tools") { Description = "Let the agents run the checkers themselves while drafting. The gates still decide." });
        command.Options.Add(new Option<bool>("--ungated") { Description = "Run the checkers for the record only and keep the first result. Nothing is accepted or rejected." });
        command.Options.Add(new Option<bool>("--verbose") { Description = "Write debug logs." });
        command.SetAction((parseResult, cancellationToken) => generate(parseResult, cancellationToken));
        return command;
    }

    public static (string Directory, string Question, string? ModelStrong, string? ModelCheap, string? Endpoint) ReadAnalyse(ParseResult parseResult)
    {
        var command = (Command)parseResult.CommandResult.Command;
        var argument = command.Arguments.OfType<Argument<string>>().SingleOrDefault();
        return (
            ReadString(parseResult, Find<string>(command, "--out")) ?? ".",
            (argument is null ? null : parseResult.GetValue(argument)) ?? string.Empty,
            ReadString(parseResult, Find<string>(command, "--model-strong")),
            ReadString(parseResult, Find<string>(command, "--model-cheap")),
            ReadString(parseResult, Find<string>(command, "--endpoint")));
    }

    private static Command CreateAnalyse(Func<ParseResult, CancellationToken, Task<int>> analyse)
    {
        var command = new Command("analyse", "Read the Terraform in a directory and explain it. Writes no Terraform.");
        command.Arguments.Add(new Argument<string>("question") { Description = "What you want to know. Optional.", Arity = ArgumentArity.ZeroOrOne });
        command.Options.Add(new Option<string>("--out") { Description = "Directory to read. Defaults to the current one." });
        command.Options.Add(new Option<string>("--model-strong") { Description = $"Strong-tier model id. Defaults to {RunSettings.DefaultModel} on OpenRouter." });
        command.Options.Add(new Option<string>("--model-cheap") { Description = "Cheap-tier model id." });
        command.Options.Add(new Option<string>("--endpoint") { Description = "Local model server. Omit this to use OpenRouter." });
        command.SetAction((parseResult, cancellationToken) => analyse(parseResult, cancellationToken));
        return command;
    }

    private static Command CreateInit(Func<ParseResult, CancellationToken, Task<int>> init)
    {
        var command = new Command("init", "Read the Terraform already in a directory and prepare .iacagent. Changes nothing.");
        command.Options.Add(new Option<string>("--out") { Description = "Directory to prepare. Defaults to the current one." });
        command.Options.Add(new Option<bool>("--reset") { Description = "Discard the recorded choices as well as the cached inventory." });
        command.Options.Add(new Option<bool>("--auto-approve") { Description = "Take the first project found instead of asking." });
        command.SetAction((parseResult, cancellationToken) => init(parseResult, cancellationToken));
        return command;
    }

    private static Command CreateReview(Func<ParseResult, CancellationToken, Task<int>> review)
    {
        var command = new Command("review", "Explain a Terraform plan and the Checkov findings in its source.");
        command.Options.Add(new Option<string>("--plan") { Description = "terraform show -json output.", Required = true });
        command.Options.Add(new Option<string>("--source") { Description = "Terraform directory. Defaults to the plan file's directory." });
        command.Options.Add(new Option<string>("--model-cheap") { Description = "Cheap-tier model id." });
        command.Options.Add(new Option<string>("--endpoint") { Description = "Local model server. Omit this to use OpenRouter." });
        command.Options.Add(new Option<bool>("--verbose") { Description = "Write debug logs." });
        command.SetAction((parseResult, cancellationToken) => review(parseResult, cancellationToken));
        return command;
    }

    private static Command CreateBench(Func<ParseResult, CancellationToken, Task<int>> bench)
    {
        var command = new Command("bench", "Run a benchmark suite and write results.csv.");
        command.Options.Add(new Option<string>("--suite") { Description = "Suite JSON file.", Required = true });
        command.Options.Add(new Option<string>("--resume") { Description = "Suite folder to continue. Skips combinations that already have run.json." });
        command.Options.Add(new Option<string>("--endpoint") { Description = "Local model server. Omit this to use OpenRouter." });
        command.SetAction((parseResult, cancellationToken) => bench(parseResult, cancellationToken));
        return command;
    }

    private static Command CreateDoctor(Func<ParseResult, CancellationToken, Task<int>> doctor)
    {
        var command = new Command("doctor", "Check Terraform, Checkov, Infracost, and model access.");
        command.Options.Add(new Option<string>("--endpoint") { Description = "Local model server. Omit this to check OpenRouter." });
        command.Options.Add(new Option<bool>("--verbose") { Description = "Write debug logs." });
        command.SetAction((parseResult, cancellationToken) => doctor(parseResult, cancellationToken));
        return command;
    }

    private static Option<T> Find<T>(Command command, string name)
    {
        return command.Options.OfType<Option<T>>().Single(option => option.Name == name || option.Aliases.Contains(name));
    }

    private static string? ReadString(ParseResult parseResult, Option<string> option)
    {
        return IsSpecified(parseResult, option) ? parseResult.GetValue(option) : null;
    }

    private static int? ReadInt(ParseResult parseResult, Option<int> option)
    {
        return IsSpecified(parseResult, option) ? parseResult.GetValue(option) : null;
    }

    private static bool? ReadBool(ParseResult parseResult, Option<bool> option)
    {
        return IsSpecified(parseResult, option) ? parseResult.GetValue(option) : null;
    }

    private static bool IsSpecified(ParseResult parseResult, Option option)
    {
        return parseResult.GetResult(option) is not null;
    }
}
