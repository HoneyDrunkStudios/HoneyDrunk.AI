using Anthropic.Models.Messages;
using HoneyDrunk.AI.Abstractions.Chat;
using HoneyDrunk.AI.Abstractions.Search;
using Microsoft.Extensions.Logging;

namespace HoneyDrunk.AI.Providers.Anthropic;

/// <summary>Web search client for one configured Anthropic model.</summary>
/// <param name="modelId">The configured model identifier.</param>
/// <param name="model">The configured model options.</param>
/// <param name="api">The Messages API seam.</param>
/// <param name="logger">The logger.</param>
internal sealed partial class AnthropicWebSearchClient(string modelId, AnthropicModelOptions model, IAnthropicMessagesApi api, ILogger logger) : IWebSearchClient
{
    private readonly string modelId = string.IsNullOrWhiteSpace(modelId) ? throw new ArgumentException("A model ID is required.", nameof(modelId)) : modelId;
    private readonly AnthropicModelOptions model = model ?? throw new ArgumentNullException(nameof(model));
    private readonly IAnthropicMessagesApi api = api ?? throw new ArgumentNullException(nameof(api));
    private readonly ILogger logger = logger ?? throw new ArgumentNullException(nameof(logger));

    /// <inheritdoc />
    public async Task<WebSearchCompletion> CompleteAsync(IReadOnlyList<ChatMessage> messages, WebSearchOptions options, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(options);
        ArgumentOutOfRangeException.ThrowIfLessThan(options.MaxSearches, 1);
        if (options.AllowedDomains is { Count: > 0 } && options.BlockedDomains is { Count: > 0 })
        {
            throw new ArgumentException("Set allowed domains or blocked domains, not both.", nameof(options));
        }

        var request = AnthropicRequestMapper.ToCreateParams(this.modelId, messages, new ChatOptions(MaxOutputTokens: options.MaxOutputTokens), this.model) with
        {
            Tools = [Tool(options)],
        };
        var response = await this.api.CreateAsync(request, cancellationToken).ConfigureAwait(false);
        var completion = AnthropicResponseMapper.ToWebSearchCompletion(response);
        if (!completion.IsComplete)
        {
            LogUnfinished(this.logger, completion.ModelId);
        }

        return completion;
    }

    // The basic tool, which the model calls directly: no code runs beside it, and every result it returns is in the response.
    private static WebSearchTool20250305 Tool(WebSearchOptions options)
    {
        var tool = new WebSearchTool20250305 { MaxUses = options.MaxSearches };
        if (options.AllowedDomains is { Count: > 0 } allowed)
        {
            return tool with { AllowedDomains = allowed };
        }

        return options.BlockedDomains is { Count: > 0 } blocked ? tool with { BlockedDomains = blocked } : tool;
    }

    [LoggerMessage(Level = LogLevel.Warning, Message = "Anthropic web search answer was not finished for model {ModelId}")]
    private static partial void LogUnfinished(ILogger logger, string modelId);
}
