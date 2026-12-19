using OpenAI;
using OpenAI.Chat;
using OpenAI.Embeddings;

namespace HoneyDrunk.AI.Providers.OpenAI;

internal sealed class OpenAISdkApi(OpenAIClient client) : IOpenAIApi
{
    public async Task<ChatCompletion> CompleteAsync(string model, IReadOnlyList<ChatMessage> messages, ChatCompletionOptions options, CancellationToken ct) =>
        await client.GetChatClient(model).CompleteChatAsync(messages, options, ct).ConfigureAwait(false);

    public IAsyncEnumerable<StreamingChatCompletionUpdate> StreamAsync(string model, IReadOnlyList<ChatMessage> messages, ChatCompletionOptions options, CancellationToken ct) =>
        client.GetChatClient(model).CompleteChatStreamingAsync(messages, options, ct);

    public async Task<OpenAIEmbeddingCollection> EmbedAsync(string model, IReadOnlyList<string> values, EmbeddingGenerationOptions options, CancellationToken ct) =>
        await client.GetEmbeddingClient(model).GenerateEmbeddingsAsync(values, options, ct).ConfigureAwait(false);
}
