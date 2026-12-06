using System.Text.Json;

namespace IacAgent.Host.Benchmark;

/// <summary>Reads <c>expect</c> from a suite task. A group of types is still accepted.</summary>
internal static class IntentExpect
{
    public static IReadOnlyList<IntentCheck>? Read(JsonElement task, string taskId)
    {
        if (!task.TryGetProperty("expect", out var expect))
        {
            return null;
        }

        if (expect.ValueKind != JsonValueKind.Array)
        {
            throw new InvalidOperationException($"Task '{taskId}' expect must be a list of checks.");
        }

        if (expect.GetArrayLength() == 0)
        {
            return null;
        }

        var checks = new List<IntentCheck>();
        foreach (var item in expect.EnumerateArray())
        {
            checks.Add(ReadCheck(item, taskId));
        }

        return checks;
    }

    private static IntentCheck ReadCheck(JsonElement item, string taskId)
    {
        if (item.ValueKind == JsonValueKind.Array)
        {
            return new IntentCheck([ReadGroup(item, taskId)]);
        }

        if (item.ValueKind != JsonValueKind.Object)
        {
            throw new InvalidOperationException($"Task '{taskId}' has an expect check that is not a group or an object.");
        }

        if (item.TryGetProperty("any", out var any))
        {
            return ReadAny(item, any, taskId);
        }

        if (item.TryGetProperty("link", out var link))
        {
            return ReadLink(item, link, taskId);
        }

        if (item.TryGetProperty("routes", out var routes))
        {
            return ReadList(item, routes, taskId, "routes");
        }

        if (item.TryGetProperty("text", out var text))
        {
            return ReadList(item, text, taskId, "text");
        }

        if (item.TryGetProperty("textAny", out var textAny))
        {
            return ReadList(item, textAny, taskId, "textAny");
        }

        if (item.TryGetProperty("pointsAt", out var pointsAt))
        {
            return new IntentCheck([], ReadWeight(item, taskId), PointsAt: ReadPointer(item, pointsAt, taskId));
        }

        return new IntentCheck([ReadClause(item, taskId, weightAllowed: true)], ReadWeight(item, taskId));
    }

    private static IntentCheck ReadLink(JsonElement item, JsonElement link, string taskId)
    {
        RequireOnly(item, taskId, "link");
        var name = link.ValueKind == JsonValueKind.String ? link.GetString() : null;
        if (name is null || !IntentRules.Links.Contains(name, StringComparer.Ordinal))
        {
            throw new InvalidOperationException($"Task '{taskId}' link is not a known relationship.");
        }

        return new IntentCheck([], ReadWeight(item, taskId), Link: name);
    }

    private static IntentCheck ReadList(JsonElement item, JsonElement list, string taskId, string field)
    {
        RequireOnly(item, taskId, field);
        if (list.ValueKind != JsonValueKind.Array || list.GetArrayLength() == 0)
        {
            throw new InvalidOperationException($"Task '{taskId}' {field} must be a non-empty list.");
        }

        var values = new List<string>();
        foreach (var entry in list.EnumerateArray())
        {
            if (entry.ValueKind != JsonValueKind.String || string.IsNullOrWhiteSpace(entry.GetString()))
            {
                throw new InvalidOperationException($"Task '{taskId}' {field} must be strings.");
            }

            values.Add(entry.GetString()!);
        }

        var weight = ReadWeight(item, taskId);
        return field switch
        {
            "routes" => new IntentCheck([], weight, Routes: values),
            "textAny" => new IntentCheck([], weight, TextAny: values),
            _ => new IntentCheck([], weight, Text: values),
        };
    }

    private static IntentPointer ReadPointer(JsonElement item, JsonElement body, string taskId)
    {
        RequireOnly(item, taskId, "pointsAt");
        return IntentPointer.Read(body, taskId, allowDifferent: true);
    }

    private static void RequireOnly(JsonElement item, string taskId, string field)
    {
        foreach (var property in item.EnumerateObject())
        {
            if (property.Name is not "weight" && property.Name != field)
            {
                throw new InvalidOperationException($"Task '{taskId}' {field} check cannot also set '{property.Name}'.");
            }
        }
    }

    private static IntentCheck ReadAny(JsonElement item, JsonElement any, string taskId)
    {
        foreach (var property in item.EnumerateObject())
        {
            if (property.Name is not ("any" or "weight"))
            {
                throw new InvalidOperationException($"Task '{taskId}' any-check cannot also set '{property.Name}'.");
            }
        }

        if (any.ValueKind != JsonValueKind.Array || any.GetArrayLength() == 0)
        {
            throw new InvalidOperationException($"Task '{taskId}' any must be a non-empty list.");
        }

        var clauses = new List<IntentClause>();
        foreach (var entry in any.EnumerateArray())
        {
            if (entry.ValueKind != JsonValueKind.Object)
            {
                throw new InvalidOperationException($"Task '{taskId}' any contains a check that is not an object.");
            }

            clauses.Add(ReadClause(entry, taskId, weightAllowed: false));
        }

        return new IntentCheck(clauses, ReadWeight(item, taskId));
    }

    private static IntentClause ReadGroup(JsonElement group, string taskId)
    {
        if (group.GetArrayLength() == 0)
        {
            throw new InvalidOperationException($"Task '{taskId}' has an empty expect group.");
        }

        var types = new List<string>();
        foreach (var type in group.EnumerateArray())
        {
            types.Add(RequireType(type.ValueKind == JsonValueKind.String ? type.GetString() : null, taskId));
        }

        return new IntentClause(types, 1, IntentClause.None);
    }

    private static IntentClause ReadClause(JsonElement clause, string taskId, bool weightAllowed)
    {
        foreach (var property in clause.EnumerateObject())
        {
            if (property.Name is "types" or "min" or "attr" || (weightAllowed && property.Name == "weight"))
            {
                continue;
            }

            throw new InvalidOperationException($"Task '{taskId}' expect check has an unknown field '{property.Name}'.");
        }

        return new IntentClause(ReadTypes(clause, taskId), ReadMin(clause, taskId), ReadAttr(clause, taskId));
    }

    private static decimal ReadWeight(JsonElement item, string taskId)
    {
        if (!item.TryGetProperty("weight", out var weight))
        {
            return 1m;
        }

        if (!weight.TryGetDecimal(out var value) || value <= 0)
        {
            throw new InvalidOperationException($"Task '{taskId}' weight must be a number greater than 0.");
        }

        return value;
    }

    private static IReadOnlyList<string> ReadTypes(JsonElement clause, string taskId)
    {
        if (!clause.TryGetProperty("types", out var types))
        {
            throw new InvalidOperationException($"Task '{taskId}' expect check needs types.");
        }

        if (types.ValueKind == JsonValueKind.String)
        {
            return [RequireType(types.GetString(), taskId)];
        }

        if (types.ValueKind != JsonValueKind.Array || types.GetArrayLength() == 0)
        {
            throw new InvalidOperationException($"Task '{taskId}' types must be a resource type or a non-empty list.");
        }

        var values = new List<string>();
        foreach (var type in types.EnumerateArray())
        {
            values.Add(RequireType(type.ValueKind == JsonValueKind.String ? type.GetString() : null, taskId));
        }

        return values;
    }

    private static int ReadMin(JsonElement clause, string taskId)
    {
        if (!clause.TryGetProperty("min", out var min))
        {
            return 1;
        }

        if (!min.TryGetInt32(out var value) || value < 1)
        {
            throw new InvalidOperationException($"Task '{taskId}' min must be an integer of 1 or more.");
        }

        return value;
    }

    private static IReadOnlyDictionary<string, string> ReadAttr(JsonElement clause, string taskId)
    {
        if (!clause.TryGetProperty("attr", out var attr))
        {
            return IntentClause.None;
        }

        if (attr.ValueKind != JsonValueKind.Object)
        {
            throw new InvalidOperationException($"Task '{taskId}' attr must be an object of strings.");
        }

        var values = new Dictionary<string, string>(StringComparer.Ordinal);
        foreach (var property in attr.EnumerateObject())
        {
            if (property.Value.ValueKind != JsonValueKind.String || string.IsNullOrEmpty(property.Value.GetString()))
            {
                throw new InvalidOperationException($"Task '{taskId}' attr '{property.Name}' needs a pattern.");
            }

            values[property.Name] = property.Value.GetString()!;
        }

        return values;
    }

    private static string RequireType(string? text, string taskId)
    {
        if (string.IsNullOrWhiteSpace(text))
        {
            throw new InvalidOperationException($"Task '{taskId}' has an empty resource type in expect.");
        }

        return text;
    }
}
