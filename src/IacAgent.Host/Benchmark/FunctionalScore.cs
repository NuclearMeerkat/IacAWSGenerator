using System.Globalization;

using IacAgent.Host.Recording;

namespace IacAgent.Host.Benchmark;

/// <summary>Scores one run for functional fit. Each factor is separate so later formulas can reuse it.</summary>
internal static class FunctionalScore
{
    private const string ValidateGate = "validate";

    /// <summary>1 when the last attempt's validate gate passed, otherwise 0.</summary>
    public static int VGate(IReadOnlyList<RunGateDocument>? gates)
    {
        return gates?.Any(gate => gate.Name == ValidateGate && gate.Passed) == true ? 1 : 0;
    }

    /// <summary>True when one type in the group is present. A null inventory counts as none.</summary>
    public static bool GroupMet(IReadOnlyList<string> group, IReadOnlyDictionary<string, int>? types)
    {
        return group.Any(type => types is not null && types.TryGetValue(type, out var count) && count > 0);
    }

    /// <summary>Found expect groups divided by the groups in the list. Null when the task has no list.</summary>
    public static decimal? SIntent(IReadOnlyList<IReadOnlyList<string>>? expect, IReadOnlyDictionary<string, int>? types)
    {
        if (expect is null || expect.Count == 0)
        {
            return null;
        }

        var found = expect.Count(group => GroupMet(group, types));
        return (decimal)found / expect.Count;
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
