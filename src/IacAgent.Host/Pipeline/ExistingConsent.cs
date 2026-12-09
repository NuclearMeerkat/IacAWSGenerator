using System.Globalization;

using IacAgent.Core;

using Microsoft.Extensions.Logging;

namespace IacAgent.Host.Pipeline;

/// <summary>
/// Tells the user what is already in the directory and asks before adding to it.
/// </summary>
/// <remarks>
/// The consent is informational; the protection is <see cref="OwnershipGuard"/>, which the host
/// enforces. That is why the question defaults to yes and why an unanswerable one proceeds: with no
/// terminal there is nobody to ask, the ownership rules still hold, and refusing would make the tool
/// unusable from a script. An explicit refusal is honoured.
/// </remarks>
internal static class ExistingConsent
{
    /// <summary>Asks, and returns false only when somebody actually said no.</summary>
    public static async Task<bool> AgreedAsync(
        IUserInteraction interaction,
        ILogger logger,
        bool autoApprove,
        ExistingConfiguration existing,
        List<string> assumptions,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(interaction);
        ArgumentNullException.ThrowIfNull(existing);
        ArgumentNullException.ThrowIfNull(assumptions);
        var summary = $"{Count(existing.Files.Count, "Terraform file")} and {Count(existing.Resources.Count, "declared address")}";
        logger.LogInformation("This directory already holds {Summary}.", summary);
        assumptions.Add($"Extended an existing configuration: {summary}.");
        if (autoApprove)
        {
            return true;
        }

        var named = existing.Named.Count == 0
            ? "Your request named none of them, so none will be changed."
            : $"Your request named {string.Join(", ", existing.Named)}, so only those may change.";
        var answer = await interaction.AskAsync(
            $"This directory already holds {summary}. {named} Nothing else will be modified or removed. Continue? [Y/n]",
            cancellationToken).ConfigureAwait(false);
        if (answer is null)
        {
            assumptions.Add("Nobody was available to confirm extending the existing configuration, so the run continued under the ownership rules.");
            return true;
        }

        var declined = answer.Trim().StartsWith('n') || answer.Trim().StartsWith('N');
        if (declined)
        {
            assumptions.Add("The user declined to extend the existing configuration.");
        }

        return !declined;
    }

    private static string Count(int value, string noun)
    {
        var plural = value == 1 ? noun : noun + "s";
        return $"{value.ToString(CultureInfo.InvariantCulture)} {plural}";
    }
}
