using System.Security.Cryptography;
using System.Text;
using System.Text.Json;

using IacAgent.Core;

namespace IacAgent.Host.Terraform;

/// <summary>
/// Fetches the AWS provider's schema and keeps it, so an agent can ask whether an argument exists
/// instead of guessing.
/// </summary>
/// <remarks>
/// <para>
/// Measured on 9 December 2026: <c>terraform providers schema -json</c> returns 13 MB in about two
/// seconds, but the <c>terraform init</c> it needs first costs around 28 seconds even with
/// <c>TF_PLUGIN_CACHE_DIR</c> set. Paying that inside a run would make the tool cost more than the
/// repair iteration it saves, and it would dominate <c>tCliMs</c> in the benchmark. So the extracted
/// index is cached per machine, outside any workspace: the first lookup for a provider version pays
/// once, every run afterwards pays nothing.
/// </para>
/// <para>
/// The cache key is the version <em>constraint</em> rather than the resolved version, because the key
/// is needed before any init has happened and the resolved version only exists after one. A
/// constraint that later resolves to a newer release keeps the older index until the cache is
/// cleared. That is acceptable here: provider releases add arguments far more often than they remove
/// them, so the risk is a false "not supported" on something very new, and the gate still has the
/// final say either way.
/// </para>
/// </remarks>
internal static class ProviderSchema
{
    private const string AwsProvider = "registry.terraform.io/hashicorp/aws";
    private const string DefaultConstraint = "~> 5.0";

    /// <summary>Loads the index for one provider constraint, from the cache or by asking Terraform.</summary>
    /// <param name="processRunner">Runs Terraform.</param>
    /// <param name="constraint">The version constraint the configuration pins, or null for the default.</param>
    /// <param name="cancellationToken">Cancellation.</param>
    /// <param name="cacheRoot">
    /// Where the index is kept. Defaults to the machine's local application data, which is the point
    /// of the cache; a test passes its own directory so it neither reads nor pollutes the real one.
    /// </param>
    public static async Task<ProviderSchemaIndex?> LoadAsync(
        IProcessRunner processRunner,
        string? constraint,
        CancellationToken cancellationToken,
        string? cacheRoot = null)
    {
        ArgumentNullException.ThrowIfNull(processRunner);
        var pin = string.IsNullOrWhiteSpace(constraint) ? DefaultConstraint : constraint.Trim();
        var path = CachePath(pin, cacheRoot);
        var cached = await ReadCacheAsync(path, cancellationToken).ConfigureAwait(false);
        if (cached is not null)
        {
            return cached;
        }

        var json = await FetchAsync(processRunner, pin, cancellationToken).ConfigureAwait(false);
        if (json is null)
        {
            return null;
        }

        var index = Extract(json);
        if (index is null)
        {
            return null;
        }

        await WriteCacheAsync(path, index, cancellationToken).ConfigureAwait(false);
        return index;
    }

    /// <summary>Initialises a throwaway directory holding only the provider pin, then reads its schema.</summary>
    private static async Task<string?> FetchAsync(IProcessRunner processRunner, string constraint, CancellationToken cancellationToken)
    {
        var directory = Directory.CreateTempSubdirectory("iacagent-schema-").FullName;
        try
        {
            await File.WriteAllTextAsync(Path.Combine(directory, "main.tf"), PinFile(constraint), cancellationToken).ConfigureAwait(false);
            var init = await processRunner.RunAsync("terraform", ["init", "-backend=false", "-input=false"], directory, cancellationToken).ConfigureAwait(false);
            if (init.ExitCode != 0)
            {
                return null;
            }

            var schema = await processRunner.RunAsync("terraform", ["providers", "schema", "-json"], directory, cancellationToken).ConfigureAwait(false);
            return schema.ExitCode == 0 && schema.StandardOutput.Length > 0 ? schema.StandardOutput : null;
        }
        catch (InvalidOperationException)
        {
            return null;
        }
        catch (IOException)
        {
            return null;
        }
        finally
        {
            Delete(directory);
        }
    }

    private static string PinFile(string constraint)
    {
        return $$"""
            terraform {
              required_providers {
                aws = {
                  source  = "hashicorp/aws"
                  version = "{{constraint}}"
                }
              }
            }
            """;
    }

    /// <summary>Reduces 13 MB of schema to the argument names, which is all the question needs.</summary>
    private static ProviderSchemaIndex? Extract(string json)
    {
        try
        {
            using var document = JsonDocument.Parse(json);
            if (!document.RootElement.TryGetProperty("provider_schemas", out var providers)
                || !providers.TryGetProperty(AwsProvider, out var aws))
            {
                return null;
            }

            var resources = new Dictionary<string, ResourceShape>(StringComparer.Ordinal);
            Collect(aws, "resource_schemas", string.Empty, resources);
            Collect(aws, "data_source_schemas", HclReader.DataPrefix, resources);
            return resources.Count == 0 ? null : new ProviderSchemaIndex(resources);
        }
        catch (JsonException)
        {
            return null;
        }
    }

    private static void Collect(JsonElement provider, string section, string prefix, Dictionary<string, ResourceShape> into)
    {
        if (!provider.TryGetProperty(section, out var schemas) || schemas.ValueKind != JsonValueKind.Object)
        {
            return;
        }

        foreach (var entry in schemas.EnumerateObject())
        {
            if (!entry.Value.TryGetProperty("block", out var block))
            {
                continue;
            }

            into[prefix + entry.Name] = new ResourceShape(Names(block, "attributes"), Names(block, "block_types"));
        }
    }

    private static IReadOnlyList<string> Names(JsonElement block, string section)
    {
        if (!block.TryGetProperty(section, out var names) || names.ValueKind != JsonValueKind.Object)
        {
            return [];
        }

        return names.EnumerateObject().Select(entry => entry.Name).Order(StringComparer.Ordinal).ToList();
    }

    private static string CachePath(string constraint, string? cacheRoot)
    {
        var root = cacheRoot ?? Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData, Environment.SpecialFolderOption.Create),
            "iacagent",
            "schema");
        var key = Convert.ToHexStringLower(SHA256.HashData(Encoding.UTF8.GetBytes(constraint)))[..12];
        return Path.Combine(root, $"aws-{key}.json");
    }

    private static async Task<ProviderSchemaIndex?> ReadCacheAsync(string path, CancellationToken cancellationToken)
    {
        if (!File.Exists(path))
        {
            return null;
        }

        try
        {
            var text = await File.ReadAllTextAsync(path, cancellationToken).ConfigureAwait(false);
            return JsonSerializer.Deserialize(text, ProviderSchemaJsonContext.Default.ProviderSchemaIndex);
        }
        catch (JsonException)
        {
            return null;
        }
        catch (IOException)
        {
            return null;
        }
    }

    private static async Task WriteCacheAsync(string path, ProviderSchemaIndex index, CancellationToken cancellationToken)
    {
        try
        {
            Directory.CreateDirectory(Path.GetDirectoryName(path)!);
            await File.WriteAllTextAsync(
                path,
                JsonSerializer.Serialize(index, ProviderSchemaJsonContext.Default.ProviderSchemaIndex),
                cancellationToken).ConfigureAwait(false);
        }
        catch (IOException)
        {
            // A missing cache costs time on the next lookup and nothing else.
        }
        catch (UnauthorizedAccessException)
        {
        }
    }

    private static void Delete(string directory)
    {
        try
        {
            if (Directory.Exists(directory))
            {
                Directory.Delete(directory, recursive: true);
            }
        }
        catch (IOException)
        {
        }
        catch (UnauthorizedAccessException)
        {
        }
    }
}
