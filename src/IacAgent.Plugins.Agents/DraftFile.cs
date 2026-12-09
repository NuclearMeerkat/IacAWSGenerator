using IacAgent.Core;

namespace IacAgent.Plugins.Agents;

/// <summary>
/// One file of a draft, as a model passes it to a checking tool. The same <c>path</c> and
/// <c>content</c> shape the developer answers in, so a draft can be handed to <c>validate</c> as it
/// will later be returned.
/// </summary>
internal sealed record DraftFile(string Path, string Content)
{
    /// <summary>Converts the files a model passed, treating a missing list as no files.</summary>
    public static IReadOnlyList<GeneratedFile> ToGenerated(DraftFile[]? files)
    {
        return (files ?? [])
            .Where(file => !string.IsNullOrWhiteSpace(file.Path))
            .Select(file => new GeneratedFile(file.Path, file.Content ?? string.Empty))
            .ToList();
    }
}
