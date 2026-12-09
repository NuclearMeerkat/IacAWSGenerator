using System.Globalization;
using System.Text.RegularExpressions;

using IacAgent.Host.Terraform;

namespace IacAgent.Host.Benchmark;

/// <summary>
/// How many real resources one block declares. "Three log groups" written as one block with
/// <c>for_each</c> over three names is three, and an intent check that counted blocks would fail a
/// correct design for its style. Only literals are counted; anything else is one, which can
/// understate a count but never invents one.
/// </summary>
internal static partial class InstanceCount
{
    private const string ForEach = "for_each";
    private const string SetWrapper = "toset(";

    public static int Of(TerraformResource resource)
    {
        if (resource.Attributes.TryGetValue("count", out var count))
        {
            return int.TryParse(count.Trim(), NumberStyles.None, CultureInfo.InvariantCulture, out var literal) ? literal : 1;
        }

        // A literal map is also flattened by the reader into one for_each.<key> entry per key.
        var keys = resource.Attributes.Keys.Count(key => key.StartsWith(ForEach + ".", StringComparison.Ordinal));
        if (keys > 0)
        {
            return keys;
        }

        return resource.Attributes.TryGetValue(ForEach, out var each) ? FromCollection(each) : 1;
    }

    private static int FromCollection(string expression)
    {
        var text = expression.Trim();
        if (text.StartsWith(SetWrapper, StringComparison.Ordinal) && text.EndsWith(')'))
        {
            text = text[SetWrapper.Length..^1].Trim();
        }

        if (text.StartsWith('[') && text.EndsWith(']'))
        {
            var items = QuotedString().Count(text);
            return items > 0 ? items : 1;
        }

        if (text.StartsWith('{') && text.EndsWith('}'))
        {
            var keys = MapKey().Count(text);
            return keys > 0 ? keys : 1;
        }

        return 1;
    }

    [GeneratedRegex("\"(?:[^\"\\\\]|\\\\.)*\"")]
    private static partial Regex QuotedString();

    /// <summary>A key at the start of a line or after a comma: <c>api = ...</c> or <c>"api" = ...</c>.</summary>
    [GeneratedRegex("(?:^|[{,\\n])\\s*\"?[A-Za-z0-9_-]+\"?\\s*=(?!=)", RegexOptions.Multiline)]
    private static partial Regex MapKey();
}
