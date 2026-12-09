using IacAgent.Core;
using IacAgent.Plugins.Agents.Full;
using IacAgent.Plugins.Agents.Trio;

using Microsoft.Extensions.DependencyInjection;

namespace IacAgent.Plugins.Agents.Analyse;

/// <summary>
/// Reads a configuration and explains it. Read-only by construction: there is no
/// <see cref="AgentRole.Developer"/> in this profile, so nothing in it can write Terraform.
/// </summary>
/// <remarks>
/// A guarantee rather than a promise, and that is the point. Mistaking a change request for a
/// question wastes a run; mistaking a question for a change request modifies real infrastructure.
/// A model's classification is a hint, a missing agent is a guarantee, and the guarantee belongs on
/// the side where the damage is.
/// </remarks>
internal sealed class AnalyseProfile : IProfileDefinition
{
    /// <inheritdoc />
    public string Name => "analyse";

    /// <inheritdoc />
    public PipelineProfile Build(IServiceProvider services)
    {
        ArgumentNullException.ThrowIfNull(services);
        IAgent[] agents =
        [
            services.GetRequiredService<ArchitectAgent>(),
            services.GetRequiredService<FinOpsExplainerAgent>(),
            services.GetRequiredService<SecurityReviewerAgent>(),
        ];
        return new PipelineProfile(Name, agents, new LoopPolicy());
    }
}
