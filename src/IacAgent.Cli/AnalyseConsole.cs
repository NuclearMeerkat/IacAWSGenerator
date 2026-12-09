using IacAgent.Host.Analyse;

using Spectre.Console;

namespace IacAgent.Cli;

/// <summary>Prints an analysis, and the one thing to type next.</summary>
internal static class AnalyseConsole
{
    private const int Listed = 12;

    public static void Write(AnalyseReport report)
    {
        ArgumentNullException.ThrowIfNull(report);
        if (report.Subject is null)
        {
            AnsiConsole.MarkupLine("No Terraform files here, so there is nothing to analyse.");
            return;
        }

        WriteSubject(report.Subject);
        WriteNotes(report.Notes);
        if (report.Unavailable is not null)
        {
            AnsiConsole.MarkupLine($"[yellow]No commentary:[/] {Markup.Escape(report.Unavailable)}");
            AnsiConsole.MarkupLine("[grey]The checkers below ran without a model.[/]");
            AnsiConsole.WriteLine();
        }

        WriteFindings(report.Findings);
        AnsiConsole.WriteLine();
        AnsiConsole.MarkupLine("[grey]Nothing was changed.[/]");
    }

    private static void WriteSubject(AnalyseSubject subject)
    {
        var types = string.Join(", ", subject.ResourceTypes.Keys.Take(4));
        AnsiConsole.MarkupLine($"[bold]{subject.ResourceCount}[/] resources in {subject.FileCount} file(s). {Markup.Escape(types)}");
        if (subject.AwsProviderVersion is not null || subject.Backend is not null)
        {
            var provider = subject.AwsProviderVersion is null ? string.Empty : $"AWS provider {Markup.Escape(subject.AwsProviderVersion)}. ";
            var backend = subject.Backend is null ? "Local state." : $"{Markup.Escape(subject.Backend)} backend, not contacted.";
            AnsiConsole.MarkupLine($"[grey]{provider}{backend}[/]");
        }

        AnsiConsole.WriteLine();
    }

    private static void WriteNotes(IReadOnlyList<AnalyseNote> notes)
    {
        foreach (var note in notes)
        {
            AnsiConsole.MarkupLine($"[bold]{Markup.Escape(note.Agent)}[/]");
            AnsiConsole.MarkupLine(Markup.Escape(note.Text));
            AnsiConsole.WriteLine();
        }
    }

    /// <summary>
    /// Findings with their ids, because the id is the whole handoff: acting on an analysis is an
    /// ordinary generate run, not this command quietly growing the ability to write.
    /// </summary>
    private static void WriteFindings(IReadOnlyList<FindingDocument> findings)
    {
        if (findings.Count == 0)
        {
            AnsiConsole.MarkupLine("[green]The checkers reported nothing.[/]");
            return;
        }

        var table = new Table().Border(TableBorder.None).HideHeaders();
        table.AddColumn(string.Empty);
        table.AddColumn(string.Empty);
        table.AddColumn(string.Empty);
        foreach (var finding in findings.Take(Listed))
        {
            var where = string.IsNullOrWhiteSpace(finding.File)
                ? string.Empty
                : $"{finding.File}{(finding.Line is null ? string.Empty : ":" + finding.Line)}";
            table.AddRow(
                $"[bold]{finding.Id}[/]",
                $"[{Colour(finding.Severity)}]{Markup.Escape(finding.Severity)}[/]",
                $"{Markup.Escape(Trim(finding.Summary))}  [grey]{Markup.Escape(where)} {Markup.Escape(finding.RuleId)}[/]");
        }

        AnsiConsole.Write(table);
        if (findings.Count > Listed)
        {
            AnsiConsole.MarkupLine($"[grey]and {findings.Count - Listed} more, all of them in .iacagent/context/findings.json[/]");
        }

        AnsiConsole.WriteLine();
        AnsiConsole.MarkupLine($"Fix one with:  [bold]iacagent generate --fix {findings[0].Id}[/]");
    }

    private static string Colour(string severity)
    {
        return severity.ToUpperInvariant() switch
        {
            "CRITICAL" => "red",
            "HIGH" => "red",
            "MEDIUM" => "yellow",
            _ => "grey",
        };
    }

    private static string Trim(string summary)
    {
        const int longest = 90;
        var single = summary.ReplaceLineEndings(" ").Trim();
        return single.Length <= longest ? single : single[..longest] + "…";
    }
}
