using IacAgent.Host.Recording;
using IacAgent.Host.Terraform;


namespace IacAgent.Host.Benchmark;

/// <summary>One expect entry. A type check passes when any clause passes. Routes, text, and links are separate checks.</summary>
internal sealed record IntentCheck(
    IReadOnlyList<IntentClause> Clauses,
    decimal Weight = 1m,
    IReadOnlyList<string>? Routes = null,
    IReadOnlyList<string>? Text = null,
    string? Link = null,
    IntentPointer? PointsAt = null,
    IReadOnlyList<string>? TextAny = null)
{
    public bool IsMet(IReadOnlyList<TerraformResource> resources)
    {
        return IsMet(new IntentSource(resources, string.Empty));
    }

    public bool IsMet(IntentSource source)
    {
        if (Link is not null)
        {
            return IntentRules.HasLink(Link, source);
        }

        if (PointsAt is not null)
        {
            return PointsAt.IsMet(source.Resources);
        }

        if (Routes is not null)
        {
            return IntentRules.HasRoutes(Routes, source);
        }

        if (Text is not null)
        {
            return IntentRules.HasText(Text, source);
        }

        if (TextAny is not null)
        {
            return TextAny.Any(piece => source.HandlerText.Contains(piece, StringComparison.Ordinal));
        }

        return Clauses.Any(clause => clause.IsMet(source.Resources));
    }

    public string Label
    {
        get
        {
            if (Link is not null)
            {
                return "link[" + Link + "]";
            }

            if (PointsAt is not null)
            {
                return PointsAt.Label;
            }

            if (Routes is not null)
            {
                return "routes[" + string.Join(',', Routes) + "]";
            }

            if (Text is not null)
            {
                return "text[" + string.Join(',', Text) + "]";
            }

            if (TextAny is not null)
            {
                return "textAny[" + string.Join(',', TextAny) + "]";
            }

            return string.Join(" or ", Clauses.Select(clause => clause.Label));
        }
    }
}

/// <summary>A count of one resource type whose literal attributes match the globs.</summary>
internal sealed record IntentClause(IReadOnlyList<string> Types, int Min, IReadOnlyDictionary<string, string> Attributes)
{
    public static IReadOnlyDictionary<string, string> None { get; } = new Dictionary<string, string>(StringComparer.Ordinal);

    public bool IsMet(IReadOnlyList<TerraformResource> resources)
    {
        var matches = 0;
        foreach (var resource in resources)
        {
            if (HasType(resource.Type) && AttributesMatch(resource))
            {
                matches += InstanceCount.Of(resource);
            }
        }

        return matches >= Min;
    }

    public string Label
    {
        get
        {
            var text = string.Join(',', Types);
            if (Min != 1)
            {
                text += ">=" + Min.ToString(System.Globalization.CultureInfo.InvariantCulture);
            }

            if (Attributes.Count == 0)
            {
                return text;
            }

            var attributes = Attributes.OrderBy(pair => pair.Key, StringComparer.Ordinal).Select(pair => pair.Key + "=" + pair.Value);
            return text + "[" + string.Join(',', attributes) + "]";
        }
    }

    private bool HasType(string type)
    {
        foreach (var candidate in Types)
        {
            if (string.Equals(candidate, type, StringComparison.Ordinal))
            {
                return true;
            }
        }

        return false;
    }

    private bool AttributesMatch(TerraformResource resource)
    {
        foreach (var pair in Attributes)
        {
            if (!AnyOccurrenceMatches(resource, pair.Key, pair.Value))
            {
                return false;
            }
        }

        return true;
    }

    private static bool AnyOccurrenceMatches(TerraformResource resource, string key, string pattern)
    {
        foreach (var stored in resource.Attributes)
        {
            if (string.Equals(WithoutIndexes(stored.Key), key, StringComparison.Ordinal)
                && (AttributeGlob.IsMatch(pattern, stored.Value) || ListItemMatches(pattern, stored.Value)))
            {
                return true;
            }
        }

        return false;
    }

    private static bool ListItemMatches(string pattern, string value)
    {
        var text = value.Trim();
        if (text.Length < 2 || text[0] != '[' || text[^1] != ']')
        {
            return false;
        }

        foreach (var item in text[1..^1].Split(','))
        {
            var trimmed = item.Trim().Trim('"');
            if (trimmed.Length > 0 && AttributeGlob.IsMatch(pattern, trimmed))
            {
                return true;
            }
        }

        return false;
    }

    private static string WithoutIndexes(string key)
    {
        if (key.IndexOf('[', StringComparison.Ordinal) < 0)
        {
            return key;
        }

        var result = new System.Text.StringBuilder(key.Length);
        for (var index = 0; index < key.Length; index++)
        {
            if (key[index] != '[')
            {
                result.Append(key[index]);
                continue;
            }

            var end = key.IndexOf(']', index + 1);
            if (end < 0 || !AllDigits(key, index + 1, end))
            {
                result.Append(key[index]);
                continue;
            }

            index = end;
        }

        return result.ToString();
    }

    private static bool AllDigits(string text, int start, int end)
    {
        if (end <= start)
        {
            return false;
        }

        for (var index = start; index < end; index++)
        {
            if (!char.IsDigit(text[index]))
            {
                return false;
            }
        }

        return true;
    }
}

/// <summary>Matches a literal attribute. <c>*</c> is the only wildcard.</summary>
internal static class AttributeGlob
{
    public static bool IsMatch(string pattern, string value)
    {
        var valueIndex = 0;
        var patternIndex = 0;
        var star = -1;
        var matched = 0;
        while (valueIndex < value.Length)
        {
            if (patternIndex < pattern.Length && pattern[patternIndex] == '*')
            {
                star = patternIndex++;
                matched = valueIndex;
            }
            else if (patternIndex < pattern.Length && pattern[patternIndex] == value[valueIndex])
            {
                patternIndex++;
                valueIndex++;
            }
            else if (star >= 0)
            {
                patternIndex = star + 1;
                valueIndex = ++matched;
            }
            else
            {
                return false;
            }
        }

        while (patternIndex < pattern.Length && pattern[patternIndex] == '*')
        {
            patternIndex++;
        }

        return patternIndex == pattern.Length;
    }
}
