using OpenAI.Chat;
using OpenAI.Embeddings;

namespace HoneyDrunk.AI.Providers.OpenAI;

/// <summary>SDK boundary for deterministic testing.</summary>
internal interface IOpenAIApi
{
    /// <summary>Completes a conversation.</summary>
    /// <param name="model">Configured model identifier.</param>
    /// <param name="messages">Ordered inputs.</param>
    /// <param name="options">Per-call settings.</param>
    /// <param name="ct">Caller cancellation.</param>
    Task<ChatCompletion> CompleteAsync(string model, IReadOnlyList<ChatMessage> messages, ChatCompletionOptions options, CancellationToken ct);

    /// <summary>Streams a conversation.</summary>
    /// <param name="model">Configured model identifier.</param>
    /// <param name="messages">Ordered inputs.</param>
    /// <param name="options">Per-call settings.</param>
    /// <param name="ct">Caller cancellation.</param>
    IAsyncEnumerable<StreamingChatCompletionUpdate> StreamAsync(string model, IReadOnlyList<ChatMessage> messages, ChatCompletionOptions options, CancellationToken ct);

    /// <summary>Embeds a batch.</summary>
    /// <param name="model">Configured model identifier.</param>
    /// <param name="values">Ordered inputs.</param>
    /// <param name="options">Per-call settings.</param>
    /// <param name="ct">Caller cancellation.</param>
    Task<OpenAIEmbeddingCollection> EmbedAsync(string model, IReadOnlyList<string> values, EmbeddingGenerationOptions options, CancellationToken ct);
}
