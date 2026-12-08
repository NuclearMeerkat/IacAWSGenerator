using System.Globalization;

using IacAgent.Host.Recording;
using IacAgent.Host.Terraform;

namespace IacAgent.Host.Benchmark;

/// <summary>Scores one run for functional fit. Each factor is separate so later formulas can reuse it.</summary>
internal static class FunctionalScore
{
    private const string ValidateGate = "validate";

    /// <summary>1 when validate passed and the configuration contains resources. Otherwise 0.</summary>
    public static int VGate(IReadOnlyList<RunGateDocument>? gates, int resourceCount)
    {
        if (resourceCount <= 0)
        {
            return 0;
        }

        return ValidatePassed(gates) ? 1 : 0;
    }

    /// <summary>Whether the recorded gates show a passing validate. Also decides whether a design is worth pricing.</summary>
    public static bool ValidatePassed(IReadOnlyList<RunGateDocument>? gates)
    {
        return gates?.Any(gate => gate.Name == ValidateGate && gate.Passed) == true;
    }

    /// <summary>Passed weight divided by total weight. Null when the task has no list.</summary>
    public static decimal? SIntent(IReadOnlyList<IntentCheck>? expect, IReadOnlyList<TerraformResource> resources)
    {
        return SIntent(expect, new IntentSource(resources, string.Empty));
    }

    /// <summary>Passed weight divided by total weight. Null when the task has no list.</summary>
    public static decimal? SIntent(IReadOnlyList<IntentCheck>? expect, IntentSource source)
    {
        if (expect is null || expect.Count == 0)
        {
            return null;
        }

        decimal passed = 0;
        decimal total = 0;
        foreach (var check in expect)
        {
            total += check.Weight;
            if (check.IsMet(source))
            {
                passed += check.Weight;
            }
        }

        return total <= 0 ? null : passed / total;
    }

    /// <summary>The product of the validate factor and the intent fraction. Null when intent was not scored.</summary>
    public static decimal? SFunc(int vGate, decimal? sIntent)
    {
        return sIntent is null ? null : vGate * sIntent.Value;
    }

    public static string Format(decimal? value)
    {
        return value?.ToString("0.####", CultureInfo.InvariantCulture) ?? string.Empty;
    }
}
