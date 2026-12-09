using System.Text.Json;

using IacAgent.Core;

namespace IacAgent.Host.Terraform;

/// <summary>What Terraform says this configuration would do to things that already exist.</summary>
/// <param name="Destroyed">Addresses the plan would delete outright.</param>
/// <param name="Replaced">
/// Addresses the plan would destroy and recreate. A text comparison cannot find these — an immutable
/// attribute changed, and which attributes are immutable is not in the published provider schema.
/// This is the capability a plan buys over a diff.
/// </param>
/// <param name="Ran">
/// False when the plan could not be produced at all. The difference matters: "nothing would be
/// destroyed" and "this could not be checked" must not read the same.
/// </param>
public sealed record PlanOutcome(IReadOnlyList<string> Destroyed, IReadOnlyList<string> Replaced, bool Ran)
{
    /// <summary>Nothing was checked.</summary>
    public static PlanOutcome Unavailable { get; } = new([], [], false);

    /// <summary>Gets a value indicating whether anything that exists would be destroyed.</summary>
    public bool Destroys => Destroyed.Count > 0 || Replaced.Count > 0;
}

/// <summary>
/// Asks Terraform what a change would destroy, without credentials and without network.
/// </summary>
/// <remarks>
/// <para>
/// Measured on 9 December 2026. A plain <c>terraform plan</c> cannot run offline with the AWS
/// provider: it calls <c>STS GetCallerIdentity</c> while configuring itself, failing on an IMDS
/// timeout with no credentials and on <c>InvalidClientTokenId</c> with dummy ones. The provider's own
/// <c>skip_*</c> arguments switch that off, but they live on the user's provider block, which a run
/// does not own.
/// </para>
/// <para>
/// A Terraform override file solves it: <c>iacagent_plan_override.tf</c> merges the skip arguments
/// and a placeholder key into whatever provider block is already there. With that, a plan completes
/// in about two seconds, reads nothing from AWS, and needs no environment variable. The file is
/// written immediately before the plan and deleted immediately after, so it never coexists with a
/// gate run and is never published.
/// </para>
/// <para>
/// Output is read from <c>-json</c> rather than a saved plan file, because a configuration holding a
/// data source still fails — data sources do call AWS — and on failure no plan file is written. The
/// streamed <c>planned_change</c> lines arrive before that error and are correct, so the destroys are
/// still found in exactly the configurations where the saved-plan route gives nothing.
/// </para>
/// </remarks>
internal static class PlanCheck
{
    private const string OverrideFile = "iacagent_plan_override.tf";

    private const string Override = """
        # Written by iacagent for one plan and deleted immediately after. It lets Terraform compute a
        # plan without reaching AWS: the provider validates credentials against STS while configuring
        # itself, which a check for accidental destruction has no reason to need.
        provider "aws" {
          access_key                  = "iacagent-plan-only"
          secret_key                  = "iacagent-plan-only"
          skip_credentials_validation = true
          skip_metadata_api_check     = true
          skip_region_validation      = true
          skip_requesting_account_id  = true
        }
        """;

    /// <summary>Plans the directory and reports what would be destroyed.</summary>
    /// <remarks>
    /// Only meaningful where state exists: a <c>delete</c> appears in a plan because something is in
    /// state, which is to say it was really applied. With no state there is nothing to destroy and
    /// the plan is not worth the seconds.
    /// </remarks>
    public static async Task<PlanOutcome> RunAsync(
        IProcessRunner processRunner,
        string directory,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(processRunner);
        ArgumentNullException.ThrowIfNull(directory);
        if (!StateInventory.Exists(directory))
        {
            return PlanOutcome.Unavailable;
        }

        var path = Path.Combine(directory, OverrideFile);
        try
        {
            await File.WriteAllTextAsync(path, Override, cancellationToken).ConfigureAwait(false);
            var result = await processRunner.RunAsync(
                "terraform",
                ["plan", "-refresh=false", "-input=false", "-lock=false", "-json"],
                directory,
                cancellationToken).ConfigureAwait(false);
            return Read(result.StandardOutput);
        }
        catch (InvalidOperationException)
        {
            return PlanOutcome.Unavailable;
        }
        catch (IOException)
        {
            return PlanOutcome.Unavailable;
        }
        finally
        {
            Delete(path);
        }
    }

    /// <summary>
    /// Reads the streamed plan. The exit code is ignored on purpose: a failing data source makes
    /// Terraform exit non-zero after it has already reported the changes correctly.
    /// </summary>
    private static PlanOutcome Read(string output)
    {
        var destroyed = new List<string>();
        var replaced = new List<string>();
        var sawAnything = false;
        foreach (var line in output.Split('\n', StringSplitOptions.RemoveEmptyEntries))
        {
            var trimmed = line.Trim();
            if (trimmed.Length == 0 || trimmed[0] != '{')
            {
                continue;
            }

            try
            {
                using var document = JsonDocument.Parse(trimmed);
                var root = document.RootElement;
                if (!root.TryGetProperty("type", out var type))
                {
                    continue;
                }

                sawAnything = true;
                if (type.GetString() != "planned_change" || !root.TryGetProperty("change", out var change))
                {
                    continue;
                }

                Collect(change, destroyed, replaced);
            }
            catch (JsonException)
            {
            }
        }

        return sawAnything ? new PlanOutcome(destroyed, replaced, true) : PlanOutcome.Unavailable;
    }

    private static void Collect(JsonElement change, List<string> destroyed, List<string> replaced)
    {
        var action = change.TryGetProperty("action", out var actionElement) ? actionElement.GetString() : null;
        var address = change.TryGetProperty("resource", out var resource)
            && resource.TryGetProperty("addr", out var addr)
            ? addr.GetString()
            : null;
        if (string.IsNullOrWhiteSpace(address))
        {
            return;
        }

        if (action == "delete")
        {
            destroyed.Add(address);
        }
        else if (action == "replace")
        {
            replaced.Add(address);
        }
    }

    private static void Delete(string path)
    {
        try
        {
            if (File.Exists(path))
            {
                File.Delete(path);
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
