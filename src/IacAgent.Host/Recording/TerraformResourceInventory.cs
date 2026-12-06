using IacAgent.Core;

namespace IacAgent.Host.Recording;

/// <summary>Counts top-level Terraform resource blocks. It is not an HCL parser.</summary>
internal static class TerraformResourceInventory
{
    public static IReadOnlyList<TerraformResource> Read(IEnumerable<GeneratedFile> files)
    {
        ArgumentNullException.ThrowIfNull(files);
        var resources = new List<TerraformResource>();
        var locals = new Dictionary<string, string>(StringComparer.Ordinal);
        var variables = new Dictionary<string, string>(StringComparer.Ordinal);
        foreach (var file in files)
        {
            if (!file.RelativePath.EndsWith(".tf", StringComparison.OrdinalIgnoreCase))
            {
                continue;
            }

            var document = HclReader.ReadFile(file.Content);
            resources.AddRange(document.Resources);
            foreach (var pair in document.Locals)
            {
                locals[pair.Key] = pair.Value;
            }

            foreach (var pair in document.Variables)
            {
                variables[pair.Key] = pair.Value;
            }
        }

        return LiteralBinding.Apply(resources, locals, variables);
    }

    public static Result Count(IEnumerable<GeneratedFile> files)
    {
        var counts = new SortedDictionary<string, int>(StringComparer.Ordinal);
        foreach (var resource in Read(files))
        {
            if (resource.Type.StartsWith("provider.", StringComparison.Ordinal))
            {
                continue;
            }

            counts[resource.Type] = counts.TryGetValue(resource.Type, out var current) ? current + 1 : 1;
        }

        return new Result(counts.Values.Sum(), counts);
    }

    /// <summary>One line: the path, then each <c>type.name</c> the file declares.</summary>
    public static string Describe(GeneratedFile file)
    {
        ArgumentNullException.ThrowIfNull(file);
        if (!file.RelativePath.EndsWith(".tf", StringComparison.OrdinalIgnoreCase))
        {
            return file.RelativePath;
        }

        var names = HclReader.Read(file.Content).Select(resource => resource.Type + "." + resource.Name).ToList();
        return names.Count == 0 ? file.RelativePath : file.RelativePath + ": " + string.Join(", ", names);
    }

    internal sealed record Result(int Count, IReadOnlyDictionary<string, int> Types);
}
