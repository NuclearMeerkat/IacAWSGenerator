using IacAgent.Core;

using Microsoft.Extensions.Logging;

namespace IacAgent.Host.Pipeline;

/// <summary>One gate's verdict and how long it took.</summary>
internal readonly record struct GatePass(GateResult Result, long DurationMs);

/// <summary>Runs the gates in order and times each one.</summary>
internal sealed class GateRunner(IReadOnlyList<IGate> gates, ILogger logger)
{
    /// <summary>Checks the artifact against every gate that applies.</summary>
    public async Task<IReadOnlyList<GatePass>> RunAsync(Artifact artifact, CancellationToken cancellationToken)
    {
        var results = new List<GatePass>();
        foreach (var gate in gates)
        {
            if (SkipInfracost(gate, results))
            {
                logger.LogInformation("Skipping infracost because validate failed.");
                continue;
            }

            results.Add(await RunOneAsync(gate, artifact, cancellationToken).ConfigureAwait(false));
        }

        return results;
    }

    /// <summary>
    /// Pricing a configuration that does not parse wastes the run. Infracost reached its 180-second
    /// timeout in seven of eight invocations on 7 December, every one of them after a failed
    /// validate.
    /// </summary>
    private static bool SkipInfracost(IGate gate, List<GatePass> results)
    {
        return gate.Name == KnownGates.Infracost
            && results.Exists(pass => pass.Result.GateName == KnownGates.Validate && !pass.Result.Passed);
    }

    private async Task<GatePass> RunOneAsync(IGate gate, Artifact artifact, CancellationToken cancellationToken)
    {
        logger.LogInformation("Running gate {Gate}.", gate.Name);
        var watch = System.Diagnostics.Stopwatch.StartNew();
        var result = await gate.CheckAsync(artifact, cancellationToken).ConfigureAwait(false);
        watch.Stop();
        return new GatePass(result, watch.ElapsedMilliseconds);
    }
}
