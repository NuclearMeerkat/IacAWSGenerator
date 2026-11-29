namespace IacAgent.Core;

/// <summary>Input and output token counts, a USD cost when one is known, and decode time after the first token.</summary>
public sealed record TokenCount(int Input, int Output, decimal? CostUsd = null, long DecodeMs = 0)
{
    /// <summary>Adds another count. A missing cost stays missing until one side has a cost.</summary>
    public TokenCount Plus(TokenCount? other)
    {
        if (other is null)
        {
            return this;
        }

        decimal? cost = CostUsd is null && other.CostUsd is null ? null : (CostUsd ?? 0m) + (other.CostUsd ?? 0m);
        return new TokenCount(Input + other.Input, Output + other.Output, cost, DecodeMs + other.DecodeMs);
    }
}
