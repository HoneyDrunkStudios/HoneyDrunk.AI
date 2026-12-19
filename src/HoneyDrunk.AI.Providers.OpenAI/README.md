# HoneyDrunk.AI.Providers.OpenAI

Text chat, streaming and embeddings for .NET 11 hosts using the official [OpenAI SDK](https://www.nuget.org/packages/OpenAI/2.15.0). Built, not released.

## Register in the host

```csharp
using HoneyDrunk.AI;
using HoneyDrunk.AI.Providers.OpenAI;

services.AddLogging();
services.AddHoneyDrunkAI();
services.AddOpenAIModelProvider(options =>
{
    options.ApiKey = keyFromVault;
    foreach (var model in chatModelsFromAppConfiguration)
    {
        options.Models.Add(model);
    }

    foreach (var model in embeddingModelsFromAppConfiguration)
    {
        options.EmbeddingModels.Add(model);
    }
});
```

Configure at least one model. IDs are case-sensitive and unique across both lists. Keep the key in Vault. Never bind it from the model configuration.

- Each `OpenAIModelOptions` needs a `ModelId`, positive `MaxContextTokens`, `DefaultMaxOutputTokens` within the context window, and positive `InputCostPerKToken` and `OutputCostPerKToken`. Set `SupportsStreaming` and `SupportedRegions` from the host. Vision and tool calling must stay disabled.
- Each `OpenAIEmbeddingModelOptions` needs a `ModelId`, positive `Dimensions` and positive `InputCostPerKToken`. For fixed-size models set the native width. Enable `SupportsDimensions` only when the model accepts the API dimensions parameter. In that case the configured width is the default and maximum a caller may request.

Register Anthropic alongside OpenAI as needed. Resolve the router and providers in the request scope for Kernel telemetry. The chat router sees only chat models. For embeddings, select the provider with `ProviderId == OpenAIModelProvider.Id` from `IEnumerable<IModelProvider>` and supply its `GetEmbeddingGenerator(configuredId)` to the consumer. Downstream code uses the existing Abstractions contracts.

## Requests and failures

Text turns retain their order. End with a user turn. The output cap defaults to the configured budget. Set temperature only for models that accept it. A length stop returns the partial answer with a warning. Streaming yields text deltas and one final update after the finish reason and usage. A refusal or content filter raises `OpenAIRefusalException`. Discard any provisional deltas on failure.

[Embedding limits](https://developers.openai.com/api/reference/resources/embeddings/methods/create/) apply to one batch. An empty sequence returns no vectors. The provider rejects empty strings, more than 2,048 inputs, more than 8,192 tokens per input or more than 300,000 tokens overall before dispatch. It counts locally with the bundled cl100k_base tokenizer. Split oversized batches at the caller. Each valid batch makes one logical request. Vectors are checked for count, index and width and returned in original order.

`MaxRetries` defaults to zero. Retries can incur duplicate charges. `Timeout` optionally sets the SDK network timeout. Caller cancellation remains cancellation. A timeout raises `TimeoutException`. Other SDK failures and incomplete results raise `OpenAIProviderException` with HTTP status when available. No raw service error is retained.

Each dispatched operation records the configured model and reported tokens in the cost ledger. Estimated cost is the sum of each token count times its configured rate divided by 1,000. Traces use Kernel or the standalone `HoneyDrunk.AI` activity source and include latency. Interrupted calls without usage report zero counts and `honeydrunk.ai.usage_reported=false`. Actual charges may differ. Prompts, completions, vectors and credentials stay out of these diagnostics.

## Optional paid check

Outside CI, supply `OPENAI_API_KEY` securely, choose a compatible chat model in `HONEYDRUNK_AI_OPENAI_LIVE_MODEL` and set `HONEYDRUNK_AI_OPENAI_LIVE=1`. From the repository root run one billable chat request with

```sh
dotnet test tests/HoneyDrunk.AI.Providers.OpenAI.Tests -c Release --filter FullyQualifiedName~OpenAILiveSmokeTests
```

The smoke test does not exercise live embeddings.
