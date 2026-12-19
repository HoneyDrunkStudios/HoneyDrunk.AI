using OpenAI.Chat;
using OpenAI.Embeddings;
using System.Runtime.CompilerServices;

namespace HoneyDrunk.AI.Providers.OpenAI.Tests;

/// <summary>Records requests in memory and returns SDK fixtures.</summary>
internal sealed class FakeApi : IOpenAIApi
{
    internal Exception? Error { get; set; }

    internal ChatCompletion? Reply { get; set; }

    internal List<StreamingChatCompletionUpdate> Updates { get; } = [];

    internal OpenAIEmbeddingCollection? Vectors { get; set; }

    internal IReadOnlyList<ChatMessage>? Turns { get; private set; }

    internal ChatCompletionOptions? ChatSettings { get; private set; }

    internal EmbeddingGenerationOptions? EmbeddingSettings { get; private set; }

    internal IReadOnlyList<string>? Inputs { get; private set; }

    /// <inheritdoc />
    public Task<ChatCompletion> CompleteAsync(string model, IReadOnlyList<ChatMessage> messages, ChatCompletionOptions options, CancellationToken ct)
    {
        this.Turns = messages;
        this.ChatSettings = options;
        return Task.FromResult(this.Reply ?? throw this.Error ?? new InvalidOperationException());
    }

    /// <inheritdoc />
    public async IAsyncEnumerable<StreamingChatCompletionUpdate> StreamAsync(
        string model, IReadOnlyList<ChatMessage> messages, ChatCompletionOptions options, [EnumeratorCancellation] CancellationToken ct)
    {
        await Task.Yield();
        foreach (var update in this.Updates)
        {
            yield return update;
        }

        if (this.Error is not null)
        {
            throw this.Error;
        }
    }

    /// <inheritdoc />
    public Task<OpenAIEmbeddingCollection> EmbedAsync(string model, IReadOnlyList<string> values, EmbeddingGenerationOptions options, CancellationToken ct)
    {
        this.Inputs = values;
        this.EmbeddingSettings = options;
        return Task.FromResult(this.Vectors ?? throw this.Error ?? new InvalidOperationException());
    }
}
