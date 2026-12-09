using IacAgent.Core;

using Spectre.Console;

namespace IacAgent.Cli;

internal static class GenerateConsole
{
    public static void Write(RunOutcome outcome, string outputDirectory, string? message = null)
    {
        var runPath = Path.Combine(outputDirectory, "run.json");
        if (outcome == RunOutcome.Succeeded)
        {
            AnsiConsole.MarkupLine("[green]Gates passed.[/]");
        }
        else if (outcome == RunOutcome.Declined)
        {
            AnsiConsole.MarkupLine($"[yellow]{Markup.Escape(message ?? "This tool writes AWS infrastructure, and the request does not ask for any.")}[/]");
        }
        else if (outcome == RunOutcome.Emitted)
        {
            AnsiConsole.MarkupLine("[yellow]Written without an acceptance check.[/] What the checkers said is in run.json.");
        }
        else if (outcome == RunOutcome.ConfigError)
        {
            AnsiConsole.MarkupLine("[red]The profile is not registered.[/]");
        }
        else if (outcome == RunOutcome.BudgetExceeded)
        {
            AnsiConsole.MarkupLine("[red]The design is over the monthly budget.[/] See escalation.md.");
        }
        else if (outcome == RunOutcome.NeedsHuman)
        {
            AnsiConsole.MarkupLine("[yellow]A decision needs a person.[/] Assumptions are in run.json.");
        }
        else if (outcome == RunOutcome.Cancelled)
        {
            AnsiConsole.MarkupLine("[yellow]Stopped. Nothing was changed.[/]");
        }
        else
        {
            AnsiConsole.MarkupLine("[red]The run stopped before the gates passed.[/] See escalation.md.");
        }

        WriteExisting(runPath);
        AnsiConsole.WriteLine($"Outcome: {outcome}");
        AnsiConsole.WriteLine($"run.json: {runPath}");
    }

    /// <summary>
    /// Says what was left to the directory's owner.
    /// </summary>
    /// <remarks>
    /// A brownfield run can pass the gates while blocking findings remain in files it was right not
    /// to touch. "Gates passed" on its own would read as "the project is clean" when only the part
    /// this run wrote is, so the difference is stated rather than left in run.json.
    /// </remarks>
    private static void WriteExisting(string runPath)
    {
        var existing = ReadExisting(runPath);
        if (existing is null)
        {
            return;
        }

        var (files, named, notOurs) = existing.Value;
        var scope = named == 0
            ? "none of which your request named"
            : $"{named} of which your request named";
        AnsiConsole.MarkupLine($"[grey]{files} file(s) were here before this run, {scope}. They were not changed.[/]");
        if (notOurs > 0)
        {
            AnsiConsole.MarkupLine(
                $"[yellow]{notOurs} blocking finding(s) are in those files.[/] They were reported, not fixed. This run only accounts for what it wrote.");
        }
    }

    private static (int Files, int Named, int NotOurs)? ReadExisting(string runPath)
    {
        try
        {
            if (!File.Exists(runPath))
            {
                return null;
            }

            using var document = System.Text.Json.JsonDocument.Parse(File.ReadAllText(runPath));
            if (!document.RootElement.TryGetProperty("existing", out var existing))
            {
                return null;
            }

            return (Read(existing, "files"), Read(existing, "named"), Read(existing, "notOurs"));
        }
        catch (System.Text.Json.JsonException)
        {
            return null;
        }
        catch (IOException)
        {
            return null;
        }
    }

    private static int Read(System.Text.Json.JsonElement element, string name)
    {
        return element.TryGetProperty(name, out var value) && value.TryGetInt32(out var number) ? number : 0;
    }
}
