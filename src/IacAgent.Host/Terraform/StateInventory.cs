using System.Text.Json;

namespace IacAgent.Host.Terraform;

/// <summary>
/// The resources a local state file records as existing.
/// </summary>
/// <remarks>
/// <para>
/// This is the half of destroy detection that needs nothing from AWS. Whether a change would destroy
/// something is a diff between what state records and what the configuration declares; neither side
/// is a question for the provider.
/// </para>
/// <para>
/// <c>terraform plan</c> was the first choice and cannot be used. Measured on 9 December 2026: the
/// AWS provider 5.x calls <c>STS GetCallerIdentity</c> while configuring itself, so a plan fails with
/// an IMDS timeout when no credentials are present and with <c>InvalidClientTokenId</c> when dummy
/// ones are. There is no offline plan with this provider. What that costs is replacement detection —
/// a change to an immutable attribute means destroy-and-create, and which attributes force that is
/// not in the published provider schema either. Removals are caught; replacements need credentials
/// and a later opt-in.
/// </para>
/// </remarks>
internal static class StateInventory
{
    private const string StateFile = "terraform.tfstate";

    /// <summary>Reads the addresses state records, or none when there is no readable local state.</summary>
    public static IReadOnlyList<string> Read(string directory)
    {
        ArgumentNullException.ThrowIfNull(directory);
        var path = Path.Combine(directory, StateFile);
        if (!File.Exists(path))
        {
            return [];
        }

        try
        {
            using var document = JsonDocument.Parse(File.ReadAllText(path));
            if (!document.RootElement.TryGetProperty("resources", out var resources) || resources.ValueKind != JsonValueKind.Array)
            {
                return [];
            }

            return resources.EnumerateArray().Select(Address).OfType<string>().ToList();
        }
        catch (JsonException)
        {
            return [];
        }
        catch (IOException)
        {
            return [];
        }
    }

    /// <summary>Whether this directory has local state at all. Remote state is not reachable from here.</summary>
    public static bool Exists(string directory)
    {
        ArgumentNullException.ThrowIfNull(directory);
        return File.Exists(Path.Combine(directory, StateFile));
    }

    /// <summary>
    /// One state entry as a Terraform address.
    /// </summary>
    /// <remarks>
    /// Only managed resources count. A data source in state is a cached lookup, not infrastructure,
    /// so dropping one destroys nothing. Module-scoped entries keep their module prefix, which is
    /// what makes them comparable with a declared address.
    /// </remarks>
    private static string? Address(JsonElement resource)
    {
        if (!resource.TryGetProperty("mode", out var mode) || mode.GetString() != "managed")
        {
            return null;
        }

        var type = resource.TryGetProperty("type", out var typeElement) ? typeElement.GetString() : null;
        var name = resource.TryGetProperty("name", out var nameElement) ? nameElement.GetString() : null;
        if (string.IsNullOrWhiteSpace(type) || string.IsNullOrWhiteSpace(name))
        {
            return null;
        }

        var module = resource.TryGetProperty("module", out var moduleElement) ? moduleElement.GetString() : null;
        return string.IsNullOrWhiteSpace(module) ? $"{type}.{name}" : $"{module}.{type}.{name}";
    }
}
