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
    /// <summary>Gets the resource and module addresses the configuration creates.</summary>
    public IReadOnlyList<string> ResourceAddresses => Blocks
        .Where(block => HclReader.IsDeclaredResource(block.Type))
        .Select(block => block.Type + "." + block.Name)
        .ToList();

    /// <summary>
    /// Gets every address the configuration declares, data sources, variables and outputs included.
    /// This is the set the run must not redeclare, which is wider than the set it creates.
    /// </summary>
    public IReadOnlyList<string> Addresses => Blocks
        .Where(block => block.Type != HclReader.SettingsType && !block.Type.StartsWith(HclReader.ProviderPrefix, StringComparison.Ordinal))
        .Select(block => block.Type + "." + block.Name)
        .ToList();

    /// <summary>
    /// Gets the resources the configuration creates, which is what its size means. Modules count,
    /// because they stand in for the resources they create — the same rule
    /// <see cref="TerraformResourceInventory"/> uses, so a figure here matches one in a run record.
    /// </summary>
    public int ResourceCount => Blocks.Count(block => HclReader.IsDeclaredResource(block.Type));

    /// <summary>
    /// Gets the resource blocks alone, modules excluded. This is the figure to show a person, who
    /// reads the modules as their own line and would otherwise see one counted twice.
    /// </summary>
    public int ResourceBlockCount => ResourceCount - Modules.Count;

    /// <summary>Gets the output names already taken. Declaring one twice is a validate error.</summary>
    public IReadOnlyList<string> Outputs => Names(HclReader.OutputType);

    /// <summary>Gets the variable names declared, which new code reuses rather than redeclares.</summary>
    public IReadOnlyList<string> Variables => Names(HclReader.VariableType);

    /// <summary>Gets the data source addresses, so a second one is not written for the same fact.</summary>
    public IReadOnlyList<string> DataSources => Blocks
        .Where(block => block.Type.StartsWith(HclReader.DataPrefix, StringComparison.Ordinal))
        .Select(block => block.Type + "." + block.Name)
        .ToList();

    /// <summary>Gets how many of each resource type the configuration creates, modules reported separately.</summary>
    public IReadOnlyDictionary<string, int> ResourceTypes => Blocks
        .Where(block => HclReader.IsDeclaredResource(block.Type) && block.Type != HclReader.ModuleType)
        .GroupBy(block => block.Type, StringComparer.Ordinal)
        .OrderByDescending(group => group.Count())
        .ThenBy(group => group.Key, StringComparer.Ordinal)
        .ToDictionary(group => group.Key, group => group.Count(), StringComparer.Ordinal);

    private IReadOnlyList<string> Names(string type)
    {
        return Blocks.Where(block => block.Type == type).Select(block => block.Name).ToList();
    }
}
