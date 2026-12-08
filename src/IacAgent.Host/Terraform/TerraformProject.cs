namespace IacAgent.Host.Terraform;

/// <summary>A module the configuration pulls in. Its internals are never edited, so only the reference matters.</summary>
internal sealed record ModuleReference(string Name, string Source, string? Version);

/// <summary>
/// One root module read off disk. A directory is Terraform's own unit of configuration: every
/// <c>.tf</c> file in it is concatenated into a single namespace, so file boundaries are a human
/// convention and nothing has to be linked across them.
/// </summary>
/// <param name="Directory">Absolute path of the directory read.</param>
/// <param name="Files">Relative <c>.tf</c> paths, sorted, as they existed when read.</param>
/// <param name="Blocks">Every top-level block, including data sources, outputs and the settings block.</param>
/// <param name="RequiredVersion">The <c>required_version</c> constraint, when the settings block states one.</param>
/// <param name="AwsProviderVersion">
/// The AWS provider constraint. A run that adds to this configuration is bound by it, which is why it
/// is read rather than assumed.
/// </param>
/// <param name="Backend">The backend type, such as <c>s3</c>, or null for implicit local state.</param>
/// <param name="Modules">Module references, recorded and never modified.</param>
/// <param name="HasState">True when a state file sits beside the configuration.</param>
/// <param name="Initialised">True when a <c>.terraform</c> directory or lock file is present.</param>
internal sealed record TerraformProject(
    string Directory,
    IReadOnlyList<string> Files,
    IReadOnlyList<TerraformResource> Blocks,
    string? RequiredVersion,
    string? AwsProviderVersion,
    string? Backend,
    IReadOnlyList<ModuleReference> Modules,
    bool HasState,
    bool Initialised)
{
    /// <summary>Gets the addresses the configuration declares, as <c>type.name</c>, modules and data sources included.</summary>
    public IReadOnlyList<string> Addresses => Blocks
        .Where(block => block.Type != HclReader.SettingsType && !block.Type.StartsWith(HclReader.ProviderPrefix, StringComparison.Ordinal))
        .Select(block => block.Type + "." + block.Name)
        .ToList();

    /// <summary>Gets the resources the configuration creates, which is what its size means.</summary>
    public int ResourceCount => Blocks.Count(block => HclReader.IsDeclaredResource(block.Type));

    /// <summary>Gets the variable names declared, which new code has to reuse rather than redeclare.</summary>
    public IReadOnlyList<string> Outputs => Blocks
        .Where(block => block.Type == HclReader.OutputType)
        .Select(block => block.Name)
        .ToList();
}
