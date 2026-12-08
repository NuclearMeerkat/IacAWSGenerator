namespace IacAgent.Core;

/// <summary>
/// What the target directory already held before this run started. The set is a snapshot taken once,
/// before the first developer call, and never updated: a run that writes <c>main.tf</c> in iteration
/// one must still own it in iteration two, rather than treating it as somebody else's work and asking
/// permission to touch what it just wrote.
/// </summary>
/// <param name="Files">Relative paths of the Terraform files that existed before the run.</param>
/// <param name="Resources">Addresses declared in those files, such as <c>aws_s3_bucket.uploads</c>.</param>
/// <param name="Named">
/// Addresses from <paramref name="Resources"/> that the request named, so the user has authorised
/// changing them. Everything else in <paramref name="Resources"/> is reported, never modified.
/// </param>
public sealed record ExistingConfiguration(
    IReadOnlyList<string> Files,
    IReadOnlyList<string> Resources,
    IReadOnlyList<string> Named)
{
    /// <summary>An empty snapshot, for a run that starts from an empty directory.</summary>
    public static ExistingConfiguration None { get; } = new([], [], []);

    /// <summary>Gets a value indicating whether anything existed before the run.</summary>
    public bool IsEmpty => Files.Count == 0 && Resources.Count == 0;

    /// <summary>Reports whether the run may change <paramref name="relativePath"/> at all.</summary>
    /// <remarks>
    /// A path the run created is absent from <see cref="Files"/> and therefore owned, which is why
    /// the snapshot must not be refreshed between iterations.
    /// </remarks>
    public bool Owns(string relativePath)
    {
        ArgumentNullException.ThrowIfNull(relativePath);
        return !Files.Contains(relativePath, StringComparer.OrdinalIgnoreCase);
    }
}
