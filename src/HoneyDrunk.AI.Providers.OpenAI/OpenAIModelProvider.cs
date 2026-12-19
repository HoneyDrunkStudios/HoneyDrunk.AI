using HoneyDrunk.AI.Abstractions.Chat;
using HoneyDrunk.AI.Abstractions.Embeddings;
using HoneyDrunk.AI.Abstractions.Providers;
using Microsoft.Extensions.Logging;

namespace HoneyDrunk.AI.Providers.OpenAI;

/// <summary>Serves only models configured by the host.</summary>
public sealed class OpenAIModelProvider : IModelProvider
{
    /// <summary>Stable provider identifier.</summary>
    public const string Id = "openai";

    private readonly OpenAIProviderOptions options;
    private readonly IOpenAIApi api;
    private readonly ILogger logger;
    private readonly InferenceRecorder recorder;

    internal OpenAIModelProvider(OpenAIProviderOptions options, IOpenAIApi api, ILogger logger, InferenceRecorder recorder)
    {
        this.options = options;
        this.api = api;
        this.logger = logger;
        this.recorder = recorder;
    }

    /// <inheritdoc />
    public string ProviderId => Id;

    /// <summary>Gets chat candidates only. The router cannot route embedding requests.</summary>
    public ModelCapabilityDeclaration[] DeclaredCapabilities => this.CreateCapabilitySnapshot();

    /// <inheritdoc />
    public IChatClient GetChatClient(string modelId)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(modelId);
        var model = this.options.Models.FirstOrDefault(item => item.ModelId == modelId)
            ?? throw new ArgumentException("Unknown OpenAI chat model.", nameof(modelId));
        return new OpenAIChatClient(model, this.api, this.recorder, this.logger);
    }

    /// <inheritdoc />
    public IEmbeddingGenerator GetEmbeddingGenerator(string modelId)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(modelId);
        var model = this.options.EmbeddingModels.FirstOrDefault(item => item.ModelId == modelId)
            ?? throw new ArgumentException("Unknown OpenAI embedding model.", nameof(modelId));
        return new OpenAIEmbeddingGenerator(model, this.api, this.recorder);
    }

    // The contract exposes mutable arrays. Isolate each caller from the host and other routing decisions.
    private ModelCapabilityDeclaration[] CreateCapabilitySnapshot() => [.. this.options.Models.Select(DeclareChatModel)];

    private static ModelCapabilityDeclaration DeclareChatModel(OpenAIModelOptions model) => new(
        Id,
        model.ModelId,
        model.MaxContextTokens,
        model.SupportsStreaming,
        false,
        false,
        [.. model.SupportedRegions],
        model.InputCostPerKToken,
        model.OutputCostPerKToken);
}
