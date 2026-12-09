using System.Text.Json.Serialization;

namespace IacAgent.Host.Terraform;

/// <summary>
/// The argument names one resource type accepts, split by how they are written.
/// </summary>
/// <param name="Attributes">Names assigned with <c>=</c>.</param>
/// <param name="Blocks">Names written as a nested block. Telling the two apart prevents a second error.</param>
public sealed record ResourceShape(IReadOnlyList<string> Attributes, IReadOnlyList<string> Blocks);

/// <summary>
/// What a provider accepts, keyed by resource type. Extracted from
/// <c>terraform providers schema -json</c> and cached, because the full document is 13 MB and the
/// <c>terraform init</c> that produces it costs around 28 seconds even with a warm plugin cache.
/// </summary>
public sealed record ProviderSchemaIndex(IReadOnlyDictionary<string, ResourceShape> Resources)
{
    /// <summary>How many attribute names an answer lists before it stops being useful to read.</summary>
    private const int Listed = 40;

    /// <summary>
    /// Answers whether <paramref name="type"/> accepts <paramref name="attribute"/>, in a sentence.
    /// </summary>
    /// <remarks>
    /// The valuable case is the negative one. On 6 December a model wrote <c>tags</c> on
    /// <c>aws_api_gateway_deployment</c>, which accepts no such argument at any 5.x version — the
    /// argument was invented, not merely mismatched. So an unsupported answer also lists what the
    /// resource does accept, which is the information that stops the next guess.
    /// </remarks>
    public string Describe(string type, string? attribute)
    {
        ArgumentNullException.ThrowIfNull(type);
        var name = type.Trim();
        if (!Resources.TryGetValue(name, out var shape))
        {
            var close = Resources.Keys
                .Where(known => known.Contains(name, StringComparison.OrdinalIgnoreCase) || name.Contains(known, StringComparison.OrdinalIgnoreCase))
                .Take(5)
                .ToList();
            return close.Count == 0
                ? $"There is no resource type named {name} in this provider."
                : $"There is no resource type named {name}. Did you mean: {string.Join(", ", close)}?";
        }

        if (string.IsNullOrWhiteSpace(attribute))
        {
            return $"{name} accepts these arguments: {Join(shape.Attributes)}." + BlockSentence(shape);
        }

        var wanted = attribute.Trim();
        if (shape.Attributes.Contains(wanted, StringComparer.Ordinal))
        {
            return $"Yes. {name} accepts {wanted} as an argument: {wanted} = ...";
        }

        if (shape.Blocks.Contains(wanted, StringComparer.Ordinal))
        {
            return $"Yes, but {wanted} is a nested block on {name}, not an argument: {wanted} {{ ... }}";
        }

        return $"No. {name} does not accept {wanted}. It accepts: {Join(shape.Attributes)}." + BlockSentence(shape);
    }

    private static string BlockSentence(ResourceShape shape)
    {
        return shape.Blocks.Count == 0 ? string.Empty : $" Its nested blocks are: {Join(shape.Blocks)}.";
    }

    private static string Join(IReadOnlyList<string> names)
    {
        if (names.Count == 0)
        {
            return "nothing";
        }

        return names.Count <= Listed
            ? string.Join(", ", names)
            : string.Join(", ", names.Take(Listed)) + $", and {names.Count - Listed} more";
    }
}

[JsonSourceGenerationOptions(PropertyNamingPolicy = JsonKnownNamingPolicy.CamelCase)]
[JsonSerializable(typeof(ProviderSchemaIndex))]
internal sealed partial class ProviderSchemaJsonContext : JsonSerializerContext;
