using HoneyDrunk.AI.Abstractions.Embeddings;
using HoneyDrunk.AI.Telemetry;
using Microsoft.ML.Tokenizers;
using OpenAI.Embeddings;

namespace HoneyDrunk.AI.Providers.OpenAI;

/// <summary>Checks one complete batch before dispatch and restores input order by response index.</summary>
internal sealed class OpenAIEmbeddingGenerator(OpenAIEmbeddingModelOptions model, IOpenAIApi api, InferenceRecorder recorder) : IEmbeddingGenerator
{
    private const int MaxItems = 2048;
    private const int MaxInputTokens = 8192;
    private const int MaxBatchTokens = 300000;
    private static readonly Lazy<TiktokenTokenizer> Tokenizer = new(() => TiktokenTokenizer.CreateForEncoding("cl100k_base"));

    /// <inheritdoc />
    public async Task<IReadOnlyList<Embedding>> GenerateAsync(IEnumerable<string> values, EmbeddingOptions? options = null, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(values);
        var dimensions = options?.Dimensions ?? model.Dimensions;
        if (dimensions < 1 || dimensions > model.Dimensions || (!model.SupportsDimensions && dimensions != model.Dimensions))
        {
            throw new ArgumentOutOfRangeException(nameof(options));
        }

        var inputs = ValidateBatch(values, cancellationToken);
        if (inputs.Count == 0)
        {
            return [];
        }

        var request = new EmbeddingGenerationOptions { Dimensions = model.SupportsDimensions ? dimensions : null };
        await using var call = recorder.Start(InferenceTelemetry.EmbeddingGenerationActivityName, model.ModelId, model.InputCostPerKToken);
        var response = await SecretRedaction.InvokeAsync(
            () => api.EmbedAsync(model.ModelId, inputs, request, cancellationToken), cancellationToken).ConfigureAwait(false);
        call.Input = response.Usage?.InputTokenCount;
        if (!call.Input.HasValue || response.Count != inputs.Count)
        {
            throw new OpenAIProviderException();
        }

        var result = new Embedding[inputs.Count];
        foreach (var entry in response)
        {
            var index = entry.Index;
            var vector = entry.ToFloats();
            if (index < 0 || index >= result.Length || result[index] is not null || vector.Length != dimensions)
            {
                throw new OpenAIProviderException();
            }

            result[index] = new Embedding(inputs[index], vector.ToArray(), model.ModelId);
        }

        call.Completed = true;
        return result;
    }

    private static List<string> ValidateBatch(IEnumerable<string> values, CancellationToken ct)
    {
        ct.ThrowIfCancellationRequested();
        var inputs = new List<string>();
        var total = 0;
        foreach (var value in values)
        {
            ct.ThrowIfCancellationRequested();
            if (inputs.Count >= MaxItems || string.IsNullOrEmpty(value))
            {
                throw new ArgumentException("Expected at most 2048 nonempty strings.", nameof(values));
            }

            var count = Tokenizer.Value.CountTokens(value);
            total += count;
            if (count > MaxInputTokens || total > MaxBatchTokens)
            {
                throw new ArgumentException("OpenAI embedding token limit exceeded.", nameof(values));
            }

            inputs.Add(value);
        }

        return inputs;
    }
}
