using IacAgent.Core;
using IacAgent.Host.Analyse;
using IacAgent.Host.Doctor;
using IacAgent.Host.Pipeline;
using IacAgent.Host.Review;

using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;

namespace IacAgent.Host;

/// <summary>Registers the host pipeline, profile catalog, and doctor.</summary>
public static class HostServiceCollectionExtensions
{
    /// <summary>Adds host services. Gates and profiles come from plugins.</summary>
    public static IServiceCollection AddHost(this IServiceCollection services, IConfiguration configuration)
    {
        ArgumentNullException.ThrowIfNull(services);
        ArgumentNullException.ThrowIfNull(configuration);
        services.AddHttpClient();
        services.AddSingleton<ProfileCatalog>();
        services.AddSingleton<PipelineRunner>();
        services.AddSingleton<Doctor.Doctor>();
        services.AddSingleton<PlanReviewer>();
        services.AddSingleton<AnalyseCommand>();

        // A host with no front end has nobody to ask, which is a real state rather than a missing
        // dependency: the ownership rules hold either way, and a run from a script must still work.
        // A front end that can prompt registers its own and wins.
        services.TryAddSingleton<IUserInteraction, SilentInteraction>();
        return services;
    }
}

/// <summary>Answers nothing, because there is nobody there. Null means "could not ask".</summary>
internal sealed class SilentInteraction : IUserInteraction
{
    /// <inheritdoc />
    public Task<string?> AskAsync(string question, CancellationToken cancellationToken)
    {
        return Task.FromResult<string?>(null);
    }
}
