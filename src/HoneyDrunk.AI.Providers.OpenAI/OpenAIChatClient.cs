using HoneyDrunk.AI.Abstractions.Chat;
using HoneyDrunk.AI.Telemetry;
using Microsoft.Extensions.Logging;
using System.Runtime.CompilerServices;
using Sdk = OpenAI.Chat;

namespace HoneyDrunk.AI.Providers.OpenAI;

/// <summary>Maps OpenAI text completions and terminal stream updates to Grid contracts.</summary>
internal sealed partial class OpenAIChatClient(OpenAIModelOptions model, IOpenAIApi api, InferenceRecorder recorder, ILogger logger) : IChatClient
{
    /// <inheritdoc />
    public async Task<ChatCompletion> CompleteAsync(IReadOnlyList<ChatMessage> messages, ChatOptions? options = null, CancellationToken cancellationToken = default)
    {
        var request = OpenAIRequestMapper.Map(messages, options, model);
        await using var call = this.Start();
        var response = await SecretRedaction.InvokeAsync(
            () => api.CompleteAsync(model.ModelId, request.turns, request.settings, cancellationToken), cancellationToken).ConfigureAwait(false);
        SetUsage(call, response.Usage);
        this.CheckFinish(response.FinishReason, !string.IsNullOrEmpty(response.Refusal), call);
        var text = string.Concat(response.Content.Select(part => part.Text));
        call.Completed = true;
        return new ChatCompletion(new ChatMessage(ChatRole.Assistant, text), response.Model ?? model.ModelId, call.Input.GetValueOrDefault(), call.Output);
    }

    /// <inheritdoc />
    public async IAsyncEnumerable<ChatCompletionUpdate> CompleteStreamingAsync(
        IReadOnlyList<ChatMessage> messages, ChatOptions? options = null, [EnumeratorCancellation] CancellationToken cancellationToken = default)
    {
        if (!model.SupportsStreaming)
        {
            throw new NotSupportedException("Streaming is disabled for this model.");
        }

        var request = OpenAIRequestMapper.Map(messages, options, model);
        await using (var call = this.Start())
        {
            var stream = SecretRedaction.Stream(
                () => api.StreamAsync(model.ModelId, request.turns, request.settings, cancellationToken), cancellationToken);
            Sdk.ChatFinishReason? finish = null;
            var refused = false;
            await foreach (var update in stream.ConfigureAwait(false))
            {
                SetUsage(call, update.Usage);
                finish = update.FinishReason ?? finish;
                refused |= !string.IsNullOrEmpty(update.RefusalUpdate);
                if (!refused && finish != Sdk.ChatFinishReason.ContentFilter)
                {
                    foreach (var part in update.ContentUpdate.Where(part => !string.IsNullOrEmpty(part.Text)))
                    {
                        yield return new ChatCompletionUpdate(part.Text, false, model.ModelId);
                    }
                }
            }

            cancellationToken.ThrowIfCancellationRequested();
            this.CheckFinish(finish, refused, call);
            call.Completed = true;
        }

        yield return new ChatCompletionUpdate(string.Empty, true, model.ModelId);
    }

    [LoggerMessage(Level = LogLevel.Warning, Message = "OpenAI response truncated at max tokens for model {ModelId}")]
    private static partial void LogTruncated(ILogger logger, string modelId);

    private static void SetUsage(InferenceCall call, Sdk.ChatTokenUsage? usage)
    {
        if (usage is not null)
        {
            call.Input = usage.InputTokenCount;
            call.Output = usage.OutputTokenCount;
        }
    }

    private InferenceCall Start() => recorder.Start(InferenceTelemetry.ChatCompletionActivityName, model.ModelId, model.InputCostPerKToken, model.OutputCostPerKToken);

    private void CheckFinish(Sdk.ChatFinishReason? reason, bool refused, InferenceCall call)
    {
        if (refused || reason == Sdk.ChatFinishReason.ContentFilter)
        {
            throw new OpenAIRefusalException(model.ModelId, reason == Sdk.ChatFinishReason.ContentFilter);
        }

        if (!call.Input.HasValue)
        {
            throw new OpenAIProviderException();
        }

        if (reason == Sdk.ChatFinishReason.Length)
        {
            LogTruncated(logger, model.ModelId);
        }
        else if (reason != Sdk.ChatFinishReason.Stop)
        {
            throw new OpenAIProviderException();
        }
    }
}
