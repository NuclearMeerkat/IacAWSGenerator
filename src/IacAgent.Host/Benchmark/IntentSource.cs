using System.Text;

using IacAgent.Core;
using IacAgent.Host.Terraform;


namespace IacAgent.Host.Benchmark;

/// <summary>The generated configuration and the handler source the intent checks read.</summary>
internal sealed record IntentSource(IReadOnlyList<TerraformResource> Resources, string HandlerText)
{
    public int ResourceCount => Resources.Count(resource => !resource.Type.StartsWith("provider.", StringComparison.Ordinal));

    public static IntentSource From(IEnumerable<GeneratedFile> files)
    {
        var list = files.ToList();
        var text = new StringBuilder();
        foreach (var file in list)
        {
            if (IsHandler(file.RelativePath))
            {
                text.AppendLine(file.Content);
            }
        }

        return new IntentSource(TerraformResourceInventory.Read(list), text.ToString());
    }

    public static bool IsHandler(string path)
    {
        var name = path.Replace('\\', '/');
        if (name.Equals(".terraform", StringComparison.OrdinalIgnoreCase)
            || name.StartsWith(".terraform/", StringComparison.OrdinalIgnoreCase)
            || name.Contains("/.terraform/", StringComparison.OrdinalIgnoreCase)
            || name.Equals("run.json", StringComparison.OrdinalIgnoreCase)
            || name.EndsWith("/run.json", StringComparison.OrdinalIgnoreCase))
        {
            return false;
        }

        return name.EndsWith(".tf", StringComparison.OrdinalIgnoreCase)
            || name.EndsWith(".py", StringComparison.OrdinalIgnoreCase)
            || name.EndsWith(".js", StringComparison.OrdinalIgnoreCase)
            || name.EndsWith(".mjs", StringComparison.OrdinalIgnoreCase)
            || name.EndsWith(".ts", StringComparison.OrdinalIgnoreCase);
    }
}
