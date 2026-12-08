using System.Text.Encodings.Web;
using System.Text.Json;
using System.Text.Json.Serialization;
using System.Text.Json.Serialization.Metadata;

namespace IacAgent.Host.Init;

/// <summary>A module reference as recorded in <c>project.json</c>.</summary>
public sealed record ProjectModuleDocument(string Name, string Source, string? Version);

/// <summary>
/// What <c>init</c> learned about the project, stored at <c>.iacagent/context/project.json</c>.
/// Part derived from the <c>.tf</c> files and refreshed whenever they change, part declared by the
/// user and never overwritten.
/// </summary>
public sealed record ProjectDocument
{
    /// <summary>Gets the schema version, so a later reader can tell what it is holding.</summary>
    public int SchemaVersion { get; init; } = 1;

    /// <summary>Gets the root module this project works in, relative to the directory init was run on.</summary>
    public string RootModule { get; init; } = ".";

    /// <summary>Gets the Terraform files read, which is also the set the run does not own.</summary>
    public IReadOnlyList<string> Files { get; init; } = [];

    /// <summary>Gets the resource and module addresses the configuration creates.</summary>
    public IReadOnlyList<string> Resources { get; init; } = [];

    /// <summary>Gets the data source addresses, so a second one is not written for the same fact.</summary>
    public IReadOnlyList<string> DataSources { get; init; } = [];

    /// <summary>Gets the variable names new code reuses rather than redeclares.</summary>
    public IReadOnlyList<string> Variables { get; init; } = [];

    /// <summary>Gets the output names already taken. Declaring one twice is a validate error.</summary>
    public IReadOnlyList<string> Outputs { get; init; } = [];

    /// <summary>Gets the modules referenced. Their internals are never edited.</summary>
    public IReadOnlyList<ProjectModuleDocument> Modules { get; init; } = [];

    /// <summary>Gets the <c>required_version</c> constraint, when one is declared.</summary>
    public string? RequiredVersion { get; init; }

    /// <summary>Gets the AWS provider constraint that binds anything the tool adds.</summary>
    public string? AwsProviderVersion { get; init; }

    /// <summary>Gets the backend type. Init never contacts it.</summary>
    public string? Backend { get; init; }

    /// <summary>Gets a value indicating whether a state file sits beside the configuration.</summary>
    public bool HasState { get; init; }

    /// <summary>Gets a value indicating whether the directory has ever been initialised by Terraform.</summary>
    public bool Initialised { get; init; }

    /// <summary>
    /// Gets the SHA-256 of the Terraform files, so a later run can tell whether the derived parts are
    /// stale. Somebody will edit a <c>.tf</c> by hand, and a stale inventory would have the developer
    /// working from a picture that is wrong.
    /// </summary>
    public string? Hash { get; init; }
}

[JsonSourceGenerationOptions(PropertyNamingPolicy = JsonKnownNamingPolicy.CamelCase, WriteIndented = true)]
[JsonSerializable(typeof(ProjectDocument))]
internal sealed partial class ProjectJsonContext : JsonSerializerContext;

/// <summary>How <c>project.json</c> is written.</summary>
internal static class ProjectJson
{
    /// <summary>
    /// Relaxed escaping, because this file is meant to be read and hand-edited: the default encoder
    /// writes a version constraint of <c>&gt;= 1.6.0</c> as <c>>= 1.6.0</c>, which is correct
    /// JSON and unreadable to the person whose project it describes.
    /// </summary>
    public static JsonTypeInfo<ProjectDocument> TypeInfo { get; } = new ProjectJsonContext(
        new JsonSerializerOptions
        {
            PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
            WriteIndented = true,
            Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping,
        }).ProjectDocument;
}
