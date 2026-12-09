using System.Text.Json;

using IacAgent.Host.Terraform;


namespace IacAgent.Host.Benchmark;

/// <summary>A configuration reference from one resource's attribute to another resource.</summary>
internal sealed record IntentPointer(
    IReadOnlyList<string> From,
    IReadOnlyList<string> Via,
    string To,
    IReadOnlyDictionary<string, string> ToAttr,
    IntentPointer? DifferentFrom)
{
    /// <summary>
    /// How many distinct resources the references must reach. "Each Lambda has its own role" is three
    /// functions pointing at three roles; one role shared by all of them reaches one.
    /// </summary>
    public int MinTargets { get; init; } = 1;

    public string Label => "pointsAt[" + string.Join('|', From) + "." + string.Join('|', Via) + "->" + To + "]";

    public bool IsMet(IReadOnlyList<TerraformResource> resources)
    {
        var targets = TargetNames(resources);
        if (targets.Count == 0 || Instances(targets, resources) < MinTargets)
        {
            return false;
        }

        if (DifferentFrom is null)
        {
            return true;
        }

        var others = DifferentFrom.TargetNames(resources);
        return others.Count > 0 && targets.Any(name => !others.Contains(name));
    }

    public static IntentPointer Read(JsonElement body, string taskId, bool allowDifferent)
    {
        if (body.ValueKind != JsonValueKind.Object)
        {
            throw new InvalidOperationException($"Task '{taskId}' pointsAt must be an object.");
        }

        foreach (var property in body.EnumerateObject())
        {
            if (property.Name is "from" or "via" or "to" or "toAttr" or "min" || (allowDifferent && property.Name == "differentFrom"))
            {
                continue;
            }

            throw new InvalidOperationException($"Task '{taskId}' pointsAt has an unknown field '{property.Name}'.");
        }

        IntentPointer? different = null;
        if (allowDifferent && body.TryGetProperty("differentFrom", out var nested))
        {
            different = Read(nested, taskId, allowDifferent: false);
        }

        return new IntentPointer(ReadNames(body, "from", taskId), ReadNames(body, "via", taskId), ReadTo(body, taskId), ReadToAttr(body, taskId), different)
        {
            MinTargets = ReadMin(body, taskId),
        };
    }

    private static int ReadMin(JsonElement body, string taskId)
    {
        if (!body.TryGetProperty("min", out var min))
        {
            return 1;
        }

        if (min.ValueKind != JsonValueKind.Number || !min.TryGetInt32(out var value) || value < 1)
        {
            throw new InvalidOperationException($"Task '{taskId}' pointsAt min must be a whole number of at least 1.");
        }

        return value;
    }

    /// <summary>Distinct targets, each counted for every instance it declares: one role block with for_each over three names is three roles.</summary>
    private int Instances(HashSet<string> targets, IReadOnlyList<TerraformResource> resources)
    {
        return resources
            .Where(resource => resource.Type == To && targets.Contains(resource.Name))
            .Sum(InstanceCount.Of);
    }

    private HashSet<string> TargetNames(IReadOnlyList<TerraformResource> resources)
    {
        var names = new HashSet<string>(StringComparer.Ordinal);
        foreach (var resource in resources)
        {
            if (!From.Contains(resource.Type, StringComparer.Ordinal))
            {
                continue;
            }

            foreach (var attribute in Via)
            {
                if (!resource.Attributes.TryGetValue(attribute, out var value))
                {
                    continue;
                }

                var name = Referenced(value, To);
                var target = resources.FirstOrDefault(item => item.Type == To && item.Name == name);
                if (target is not null && AttributesMatch(target))
                {
                    names.Add(target.Name);
                }
            }
        }

        return names;
    }

    private bool AttributesMatch(TerraformResource resource)
    {
        foreach (var pair in ToAttr)
        {
            if (!resource.Attributes.TryGetValue(pair.Key, out var value) || !AttributeGlob.IsMatch(pair.Value, value))
            {
                return false;
            }
        }

        return true;
    }

    private static IReadOnlyList<string> ReadNames(JsonElement body, string field, string taskId)
    {
        if (!body.TryGetProperty(field, out var value))
        {
            throw new InvalidOperationException($"Task '{taskId}' pointsAt needs {field}.");
        }

        if (value.ValueKind == JsonValueKind.String && !string.IsNullOrWhiteSpace(value.GetString()))
        {
            return [value.GetString()!];
        }

        if (value.ValueKind != JsonValueKind.Array || value.GetArrayLength() == 0)
        {
            throw new InvalidOperationException($"Task '{taskId}' pointsAt {field} must be a string or a non-empty list.");
        }

        var names = new List<string>();
        foreach (var entry in value.EnumerateArray())
        {
            if (entry.ValueKind != JsonValueKind.String || string.IsNullOrWhiteSpace(entry.GetString()))
            {
                throw new InvalidOperationException($"Task '{taskId}' pointsAt {field} must be strings.");
            }

            names.Add(entry.GetString()!);
        }

        return names;
    }

    private static string ReadTo(JsonElement body, string taskId)
    {
        if (!body.TryGetProperty("to", out var value) || value.ValueKind != JsonValueKind.String || string.IsNullOrWhiteSpace(value.GetString()))
        {
            throw new InvalidOperationException($"Task '{taskId}' pointsAt needs to.");
        }

        return value.GetString()!;
    }

    private static IReadOnlyDictionary<string, string> ReadToAttr(JsonElement body, string taskId)
    {
        if (!body.TryGetProperty("toAttr", out var attr))
        {
            return IntentClause.None;
        }

        if (attr.ValueKind != JsonValueKind.Object)
        {
            throw new InvalidOperationException($"Task '{taskId}' pointsAt toAttr must be an object of strings.");
        }

        var values = new Dictionary<string, string>(StringComparer.Ordinal);
        foreach (var property in attr.EnumerateObject())
        {
            if (property.Value.ValueKind != JsonValueKind.String || string.IsNullOrEmpty(property.Value.GetString()))
            {
                throw new InvalidOperationException($"Task '{taskId}' pointsAt toAttr '{property.Name}' needs a pattern.");
            }

            values[property.Name] = property.Value.GetString()!;
        }

        return values;
    }

    private static string? Referenced(string value, string type)
    {
        var marker = type + ".";
        var index = value.IndexOf(marker, StringComparison.Ordinal);
        if (index < 0)
        {
            return null;
        }

        var start = index + marker.Length;
        var end = start;
        while (end < value.Length && (char.IsLetterOrDigit(value[end]) || value[end] is '_' or '-'))
        {
            end++;
        }

        return end == start ? null : value[start..end];
    }
}
