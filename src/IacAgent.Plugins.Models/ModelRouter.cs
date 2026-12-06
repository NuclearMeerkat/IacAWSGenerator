using System.ClientModel;

using IacAgent.Core;

using Microsoft.Extensions.AI;

using OpenAI;
using OpenAI.Chat;

namespace IacAgent.Plugins.Models;

/// <summary>Selects OpenRouter, Ollama, or another OpenAI-compatible server.</summary>
internal sealed class ModelRouter(ModelConnection connection, PriceTable prices) : IModelRouter
{
    private const string OpenRouterEndpoint = "https://openrouter.ai/api/v1";

    /// <summary>Stops one completion from using a provider reasoning budget near 2^18 tokens.</summary>
    internal const int MaxCompletionTokens = 65536;

    /// <inheritdoc />
    public string GetModelId(ModelTier tier)
    {
        return SelectModel(tier);
    }

    /// <inheritdoc />
    public ChatOptions CreateChatOptions()
    {
        return new ChatOptions
        {
            Temperature = connection.Temperature,
            MaxOutputTokens = MaxCompletionTokens,
            Reasoning = SendsReasoningEffort() ? new ReasoningOptions { Effort = ReasoningEffort.Low } : null,
        };
    }

    /// <summary>OpenRouter accepts reasoning effort. A local server may reject the field.</summary>
    private bool SendsReasoningEffort()
    {
        if (string.IsNullOrWhiteSpace(connection.Endpoint))
        {
            return true;
        }

        return Uri.TryCreate(connection.Endpoint, UriKind.Absolute, out var endpoint)
            && endpoint.Host.Contains("openrouter", StringComparison.OrdinalIgnoreCase);
    }

    /// <inheritdoc />
    public decimal? EstimateCostUsd(string modelId, int inputTokens, int outputTokens)
    {
        return prices.CostUsd(modelId, inputTokens, outputTokens);
    }

    /// <inheritdoc />
    public IChatClient GetClient(ModelTier tier)
    {
        var model = SelectModel(tier);
        if (string.IsNullOrWhiteSpace(model))
        {
            throw new InvalidOperationException($"Set a model id for the {tier.ToString().ToLowerInvariant()} tier.");
        }

        if (string.IsNullOrWhiteSpace(connection.Endpoint))
        {
            var apiKey = Environment.GetEnvironmentVariable("OPENROUTER_API_KEY");
            if (string.IsNullOrWhiteSpace(apiKey))
            {
                throw new InvalidOperationException("Set OPENROUTER_API_KEY, or pass --endpoint for a local model.");
            }

            return CreateOpenAiClient(model, apiKey, OpenRouterEndpoint);
        }

        var endpoint = new Uri(connection.Endpoint);
        if (IsOllama(endpoint))
        {
            return new OllamaSharp.OllamaApiClient(endpoint, model);
        }

        var localKey = Environment.GetEnvironmentVariable("OPENROUTER_API_KEY");
        return CreateOpenAiClient(model, string.IsNullOrWhiteSpace(localKey) ? "local" : localKey, endpoint.AbsoluteUri);
    }

    private string SelectModel(ModelTier tier)
    {
        if (tier == ModelTier.Cheap && string.IsNullOrWhiteSpace(connection.CheapModel))
        {
            return connection.StrongModel ?? string.Empty;
        }

        var selected = tier == ModelTier.Strong ? connection.StrongModel : connection.CheapModel;
        return selected ?? string.Empty;
    }

    /// <summary>Ollama is detected by port 11434 or a host name that contains "ollama".</summary>
    public static bool IsOllama(Uri endpoint)
    {
        ArgumentNullException.ThrowIfNull(endpoint);
        return endpoint.Port == 11434
            || endpoint.Host.Contains("ollama", StringComparison.OrdinalIgnoreCase);
    }

    private static IChatClient CreateOpenAiClient(string model, string apiKey, string endpoint)
    {
        return new ChatClient(
                model,
                new ApiKeyCredential(apiKey),
                new OpenAIClientOptions { Endpoint = new Uri(endpoint) })
            .AsIChatClient();
    }
}
