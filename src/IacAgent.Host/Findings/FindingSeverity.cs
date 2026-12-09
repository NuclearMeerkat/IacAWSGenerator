namespace IacAgent.Host.Findings;

/// <summary>One scanner grade. Info and an unknown grade count as <see cref="Low"/>.</summary>
internal enum FindingSeverity
{
    Critical,
    High,
    Medium,
    Low,
}

/// <summary>How many failed checks fall in each grade.</summary>
internal readonly record struct SeverityCounts(int Critical, int High, int Medium, int Low);
