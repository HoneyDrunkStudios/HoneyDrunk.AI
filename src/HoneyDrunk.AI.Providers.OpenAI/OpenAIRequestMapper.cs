using HoneyDrunk.AI.Abstractions.Chat;
using Sdk = OpenAI.Chat;

namespace HoneyDrunk.AI.Providers.OpenAI;

/// <summary>Preserve the original order of text instructions and turns.</summary>
internal static class OpenAIRequestMapper
{
    internal static (Sdk.ChatMessage[] turns, Sdk.ChatCompletionOptions settings) Map(
        IReadOnlyList<ChatMessage> messages, ChatOptions? options, OpenAIModelOptions model)
    {
        ArgumentNullException.ThrowIfNull(messages);
        if (messages.Count == 0 || messages[^1].Role != ChatRole.User)
        {
            throw new ArgumentException("A final user turn is required.", nameof(messages));
        }

        var mapped = new Sdk.ChatMessage[messages.Count];
        for (var i = 0; i < messages.Count; i++)
        {
            var message = messages[i];
            mapped[i] = message.Role switch
            {
                ChatRole.System => new Sdk.SystemChatMessage(message.Content),
                ChatRole.User => new Sdk.UserChatMessage(message.Content),
                ChatRole.Assistant => new Sdk.AssistantChatMessage(message.Content),
                ChatRole.Tool => throw new NotSupportedException("Only text chat turns are supported."),
                _ => throw new ArgumentOutOfRangeException(nameof(messages)),
            };
        }

        var limit = options?.MaxOutputTokens ?? model.DefaultMaxOutputTokens;
        if (limit < 1 || limit > model.MaxContextTokens || options?.Temperature is < 0 or > 2 or double.NaN)
        {
            throw new ArgumentOutOfRangeException(nameof(options));
        }

        return (mapped, new Sdk.ChatCompletionOptions { MaxOutputTokenCount = limit, Temperature = (float?)options?.Temperature });
    }
}
