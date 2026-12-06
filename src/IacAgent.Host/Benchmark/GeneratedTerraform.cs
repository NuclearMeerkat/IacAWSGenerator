using IacAgent.Core;

namespace IacAgent.Host.Benchmark;

/// <summary>Reads the generated files written beside a run. <c>.terraform</c> is ignored.</summary>
internal static class GeneratedTerraform
{
    public static IntentSource Read(string directory)
    {
        if (string.IsNullOrWhiteSpace(directory) || !Directory.Exists(directory))
        {
            return new IntentSource([], string.Empty);
        }

        var files = new List<GeneratedFile>();
        foreach (var path in Directory.EnumerateFiles(directory, "*", SearchOption.AllDirectories))
        {
            var relative = Path.GetRelativePath(directory, path).Replace('\\', '/');
            if (!IntentSource.IsHandler(relative))
            {
                continue;
            }

            files.Add(new GeneratedFile(relative, File.ReadAllText(path)));
        }

        return IntentSource.From(files);
    }
}
