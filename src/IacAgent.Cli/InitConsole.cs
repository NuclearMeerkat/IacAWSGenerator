using IacAgent.Host.Init;

using Spectre.Console;

namespace IacAgent.Cli;

/// <summary>Prints what init found.</summary>
internal static class InitConsole
{
    /// <summary>Writes the report, or the reason nothing was written.</summary>
    public static void Write(InitReport report)
    {
        ArgumentNullException.ThrowIfNull(report);
        if (report.Cancelled)
        {
            AnsiConsole.MarkupLine("[yellow]No project chosen. Nothing was written.[/]");
            return;
        }

        if (report.Project is null)
        {
            AnsiConsole.MarkupLine("No Terraform files here. [grey]generate[/] will start from an empty directory.");
            Written(report);
            return;
        }

        WriteProject(report.Project);
        WriteNotes(report.Notes);
        Written(report);

        // The name sits one letter away from terraform init, which contacts the backend and writes
        // providers into the directory. Saying what did not happen is cheaper than the support question.
        AnsiConsole.MarkupLine("[grey]Nothing in your Terraform was changed and no backend was contacted.[/]");
    }

    private static void WriteProject(TerraformProjectSummary project)
    {
        var files = project.FileCount == 1 ? "1 Terraform file" : $"{project.FileCount} Terraform files";
        AnsiConsole.MarkupLine($"Read [bold]{files}[/] in {Markup.Escape(project.Directory)}.");
        AnsiConsole.WriteLine();

        var table = new Table().Border(TableBorder.None).HideHeaders();
        table.AddColumn(new TableColumn(string.Empty).RightAligned());
        table.AddColumn(string.Empty);
        Row(table, project.ResourceCount, "resource", Types(project.ResourceTypes));
        Row(table, project.VariableCount, "variable", string.Empty);
        Row(table, project.OutputCount, "output", string.Empty);
        Row(table, project.DataSourceCount, "data source", string.Empty);
        foreach (var module in project.Modules)
        {
            table.AddRow(string.Empty, $"[grey]module[/] {Markup.Escape(module)}");
        }

        Setting(table, "AWS provider", project.AwsProviderVersion);
        Setting(table, "Terraform", project.RequiredVersion);
        Setting(table, "Backend", project.Backend);
        AnsiConsole.Write(table);
    }

    private static void WriteNotes(IReadOnlyList<ProjectNote> notes)
    {
        if (notes.Count == 0)
        {
            return;
        }

        AnsiConsole.WriteLine();
        foreach (var note in notes)
        {
            AnsiConsole.MarkupLine($"  [grey]·[/] {Markup.Escape(note.Message)}");
        }
    }

    private static void Written(InitReport report)
    {
        AnsiConsole.WriteLine();
        if (report.Written is not null)
        {
            AnsiConsole.MarkupLine($"Wrote {Markup.Escape(report.Written)}");
        }
    }

    private static void Row(Table table, int count, string singular, string detail)
    {
        if (count == 0)
        {
            return;
        }

        var suffix = string.IsNullOrEmpty(detail) ? string.Empty : $"  [grey]{Markup.Escape(detail)}[/]";
        var label = count == 1 ? singular : singular + "s";
        table.AddRow(count.ToString(System.Globalization.CultureInfo.InvariantCulture), $"{label}{suffix}");
    }

    private static void Setting(Table table, string label, string? value)
    {
        if (!string.IsNullOrWhiteSpace(value))
        {
            table.AddRow(string.Empty, $"[grey]{label}[/] {Markup.Escape(value)}");
        }
    }

    private static string Types(IReadOnlyDictionary<string, int> types)
    {
        var named = types.Keys.Take(3).ToList();
        if (named.Count == 0)
        {
            return string.Empty;
        }

        return types.Count > named.Count
            ? string.Join(", ", named) + ", …"
            : string.Join(", ", named);
    }
}
