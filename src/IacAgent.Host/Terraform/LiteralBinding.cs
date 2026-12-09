namespace IacAgent.Host.Terraform;

/// <summary>Replaces <c>local</c> and <c>var</c> references with the literal they name. Other references stay.</summary>
internal static class LiteralBinding
{
    public static IReadOnlyList<TerraformResource> Apply(
        IReadOnlyList<TerraformResource> resources,
        IReadOnlyDictionary<string, string> locals,
        IReadOnlyDictionary<string, string> variables)
    {
        var bindings = Bindings(locals, variables);
        var bound = new List<TerraformResource>(resources.Count);
        foreach (var resource in resources)
        {
            var attributes = new Dictionary<string, string>(resource.Attributes, StringComparer.Ordinal);
            foreach (var key in attributes.Keys.ToList())
            {
                attributes[key] = Resolve(attributes[key], bindings);
            }

            bound.Add(new TerraformResource(resource.Type, resource.Name, attributes));
        }

        return bound;
    }

    private static Dictionary<string, string> Bindings(IReadOnlyDictionary<string, string> locals, IReadOnlyDictionary<string, string> variables)
    {
        var bindings = new Dictionary<string, string>(StringComparer.Ordinal);
        foreach (var pair in locals)
        {
            bindings["local." + pair.Key] = pair.Value;
        }

        foreach (var pair in variables)
        {
            bindings["var." + pair.Key] = pair.Value;
        }

        for (var pass = 0; pass < 8; pass++)
        {
            var changed = false;
            foreach (var key in bindings.Keys.ToList())
            {
                var next = Resolve(bindings[key], bindings);
                if (!string.Equals(next, bindings[key], StringComparison.Ordinal))
                {
                    bindings[key] = next;
                    changed = true;
                }
            }

            if (!changed)
            {
                break;
            }
        }

        return bindings;
    }

    private static string Resolve(string value, IReadOnlyDictionary<string, string> bindings)
    {
        var current = value;
        for (var pass = 0; pass < 8; pass++)
        {
            var next = Step(current, bindings);
            if (string.Equals(next, current, StringComparison.Ordinal))
            {
                return current;
            }

            current = next;
        }

        return current;
    }

    private static string Step(string value, IReadOnlyDictionary<string, string> bindings)
    {
        if (value.StartsWith("${", StringComparison.Ordinal) && value.EndsWith('}') && value.IndexOf("${", 2, StringComparison.Ordinal) < 0)
        {
            return value[2..^1];
        }

        if (bindings.TryGetValue(value, out var bound))
        {
            return bound;
        }

        // for_each = toset(local.names) is the usual way to repeat a block, and the count of a
        // resource depends on the list inside, so that one wrapper is looked through.
        if (value.StartsWith(SetWrapper, StringComparison.Ordinal) && value.EndsWith(')')
            && bindings.TryGetValue(value[SetWrapper.Length..^1].Trim(), out var list))
        {
            return SetWrapper + list + ")";
        }

        return value;
    }

    private const string SetWrapper = "toset(";
}
