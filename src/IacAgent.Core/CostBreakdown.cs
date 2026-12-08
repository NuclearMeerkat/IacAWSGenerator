namespace IacAgent.Core;

/// <summary>One resource's share of the monthly cost, as Infracost reported it.</summary>
public sealed record CostLine(string Address, decimal MonthlyUsd);

/// <summary>
/// What the configuration costs a month at the declared load. Given to the FinOps agent so it
/// explains figures instead of guessing at them.
/// </summary>
/// <param name="MonthlyUsd">The total, or null when no figure could be trusted.</param>
/// <param name="Lines">Per-resource costs, largest first.</param>
/// <param name="UnpricedTypes">
/// Usage-metered resource types with no entry in the load table. A missing type prices at zero
/// silently, so its presence is why <paramref name="MonthlyUsd"/> may be null: an absent figure
/// beats one that under-counts.
/// </param>
public sealed record CostBreakdown(
    decimal? MonthlyUsd,
    IReadOnlyList<CostLine> Lines,
    IReadOnlyList<string> UnpricedTypes);
