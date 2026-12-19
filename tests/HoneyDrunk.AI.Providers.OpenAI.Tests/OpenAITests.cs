using HoneyDrunk.AI.Abstractions.Chat;
using HoneyDrunk.AI.Abstractions.Cost;
using HoneyDrunk.AI.Abstractions.Embeddings;
using HoneyDrunk.AI.Abstractions.Providers;
using HoneyDrunk.AI.Abstractions.Routing;
using HoneyDrunk.AI.Providers.Anthropic;
using HoneyDrunk.AI.Telemetry;
using HoneyDrunk.Kernel.Abstractions.Telemetry;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using System.ClientModel.Primitives;
using System.Diagnostics;
using Xunit;
using static OpenAI.Embeddings.OpenAIEmbeddingsModelFactory;
using Sdk = OpenAI.Chat;

namespace HoneyDrunk.AI.Providers.OpenAI.Tests;

/// <summary>All model names and prices here are fictional examples.</summary>
public sealed class OpenAITests : IDisposable
{
    private readonly FakeApi api = new();
    private readonly ServiceProvider services;
    private readonly IServiceScope scope;
    private readonly IModelProvider provider;
    private readonly IChatClient chat;
    private readonly IEmbeddingGenerator embeddings;
    private readonly ChatMessage[] prompt = [new(ChatRole.User, "private input")];

    /// <summary>Initializes a new instance of the <see cref="OpenAITests"/> class.</summary>
    public OpenAITests()
    {
        this.services = new ServiceCollection()
            .AddHoneyDrunkAI()
            .AddScoped<ITelemetryActivityFactory>(_ => new TestActivities())
            .AddSingleton<IOpenAIApi>(this.api)
            .AddOpenAIModelProvider(Configure)
            .BuildServiceProvider(validateScopes: true);
        this.scope = this.services.CreateScope();
        this.provider = this.scope.ServiceProvider.GetRequiredService<IModelProvider>();
        this.chat = this.provider.GetChatClient("chat");
        this.embeddings = this.provider.GetEmbeddingGenerator("vector");
    }

    private Activity Span => Assert.IsType<TestActivities>(this.scope.ServiceProvider.GetRequiredService<ITelemetryActivityFactory>()).Last!;

    /// <inheritdoc />
    public void Dispose()
    {
        this.scope.Dispose();
        this.services.Dispose();
    }

    /// <summary>Router selects both chat vendors and ignores the inexpensive embedding model.</summary>
    [Fact]
    public static async Task Router_selects_configured_chat_models()
    {
        using var host = new ServiceCollection().AddLogging().AddHoneyDrunkAI()
            .AddAnthropicModelProvider(o =>
            {
                o.ApiKey = Guid.NewGuid().ToString();
                o.Models.Add(new AnthropicModelOptions { ModelId = "large", MaxContextTokens = 8000, InputCostPerKToken = 5, OutputCostPerKToken = 6 });
            })
            .AddOpenAIModelProvider(Configure)
            .AddScoped<ITelemetryActivityFactory>(_ => new TestActivities())
            .BuildServiceProvider(validateScopes: true);
        using var request = host.CreateScope();
        var router = request.ServiceProvider.GetRequiredService<IModelRouter>();
        var policy = host.GetRequiredService<IRoutingPolicy>();
        var small = await router.RouteAsync(new ChatRequestSummary(50, 10, []), policy);
        var large = await router.RouteAsync(new ChatRequestSummary(5000, 10, ["streaming"]), policy);
        Assert.Equal((provider: "openai", model: "chat"), (provider: small.ProviderId, model: small.ModelId));
        Assert.Equal((provider: "anthropic", model: "large"), (provider: large.ProviderId, model: large.ModelId));
    }

    /// <summary>Invalid configuration fails without including any credential in diagnostics.</summary>
    [Fact]
    public static void Startup_rejects_invalid_settings()
    {
        Action<OpenAIProviderOptions>[] invalid =
        [
            o => o.ApiKey = " ",
            o => o.MaxRetries = -1,
            o => o.Timeout = TimeSpan.Zero,
            o => o.Models[0].ModelId = string.Empty,
            o => o.Models[0].ModelId = o.ApiKey,
            o => o.Models[0].MaxContextTokens = 0,
            o => o.Models[0].DefaultMaxOutputTokens = 0,
            o => o.Models[0].InputCostPerKToken = 0,
            o => o.Models[0].OutputCostPerKToken = -1,
            o => o.Models[0].SupportsVision = true,
            o => o.Models[0].SupportsFunctionCalling = true,
            o => o.EmbeddingModels[0].Dimensions = 0,
            o => o.EmbeddingModels[0].InputCostPerKToken = 0,
            o => o.EmbeddingModels[0].ModelId = "chat",
            o =>
            {
                o.Models.Clear();
                o.EmbeddingModels.Clear();
            },
        ];
        foreach (var change in invalid)
        {
            var credential = Guid.NewGuid().ToString();
            using var host = new ServiceCollection().AddOpenAIModelProvider(o =>
            {
                Configure(o);
                o.ApiKey = credential;
                change(o);
            }).BuildServiceProvider();
            var error = Assert.Throws<OptionsValidationException>(() => host.GetRequiredService<IOptions<OpenAIProviderOptions>>().Value);
            Assert.DoesNotContain(credential, error.ToString(), StringComparison.Ordinal);
        }
    }

    /// <summary>Maps roles and options, reports exact SDK usage and keeps text out of spans.</summary>
    [Fact]
    public async Task Chat_maps_turns_and_accounts_for_usage()
    {
        this.api.Reply = ModelReaderWriter.Read<Sdk.ChatCompletion>(BinaryData.FromString("""
            {"model":"resolved","choices":[{"index":0,"message":{"role":"assistant","content":"private output"},"finish_reason":"length"}],
            "usage":{"prompt_tokens":10,"completion_tokens":3,"total_tokens":13}}
            """));
        var result = await this.chat.CompleteAsync(
            [new(ChatRole.System, "rules"), new(ChatRole.User, "hi"), new(ChatRole.Assistant, "hello"), .. this.prompt],
            new ChatOptions(0.5, 25));
        Assert.Collection(
            this.api.Turns!,
            m => Assert.IsType<Sdk.SystemChatMessage>(m),
            m => Assert.IsType<Sdk.UserChatMessage>(m),
            m => Assert.IsType<Sdk.AssistantChatMessage>(m),
            m => Assert.Equal("private input", Assert.IsType<Sdk.UserChatMessage>(m).Content[0].Text));
        Assert.Equal(25, this.api.ChatSettings!.MaxOutputTokenCount);
        Assert.Equal(0.5f, this.api.ChatSettings.Temperature);
        Assert.Equal("private output", result.Message.Content);
        Assert.Equal((model: "resolved", input: 10, output: 3), (model: result.ModelId, input: result.InputTokens, output: result.OutputTokens));
        Assert.Equal(InferenceTelemetry.ChatCompletionActivityName, this.Span.OperationName);
        Assert.Equal("chat", this.Span.GetTagItem(InferenceTelemetry.ModelIdTag));
        Assert.Equal(10, this.Span.GetTagItem(InferenceTelemetry.InputTokensTag));
        Assert.Equal(3, this.Span.GetTagItem(InferenceTelemetry.OutputTokensTag));
        Assert.Equal(0.016, this.Span.GetTagItem(InferenceTelemetry.EstimatedCostTag));
        Assert.NotNull(this.Span.GetTagItem("honeydrunk.ai.latency_ms"));
        Assert.DoesNotContain(this.Span.TagObjects, pair => pair.Value?.ToString()?.Contains("private", StringComparison.Ordinal) == true);
        var summary = await this.services.GetRequiredService<ICostLedger>().GetSummaryAsync("operation", DateTimeOffset.MinValue);
        Assert.Equal(0.016m, summary.TotalCost);
    }

    /// <summary>A caller cannot modify a later routing decision through either public array.</summary>
    [Fact]
    public void Chat_declarations_are_isolated()
    {
        var snapshot = this.provider.DeclaredCapabilities;
        var declaration = Assert.Single(snapshot);
        declaration.SupportedRegions[0] = "changed";
        snapshot[0] = declaration with { ModelId = "changed" };
        var next = Assert.Single(this.provider.DeclaredCapabilities);
        Assert.Equal("chat", next.ModelId);
        Assert.Equal("example", Assert.Single(next.SupportedRegions));
    }

    /// <summary>Rejects unconfigured IDs and unsupported chat before dispatch.</summary>
    [Fact]
    public async Task Invalid_requests_never_reach_sdk()
    {
        Assert.Throws<ArgumentException>(() => this.provider.GetChatClient("vector"));
        Assert.Throws<ArgumentException>(() => this.provider.GetEmbeddingGenerator("chat"));
        await Assert.ThrowsAsync<ArgumentException>(() => this.chat.CompleteAsync([]));
        await Assert.ThrowsAsync<NotSupportedException>(() => this.chat.CompleteAsync([new(ChatRole.Tool, "tool"), .. this.prompt]));
        await Assert.ThrowsAsync<ArgumentOutOfRangeException>(() => this.chat.CompleteAsync(this.prompt, new ChatOptions(MaxOutputTokens: -1)));
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => this.chat.CompleteAsync(this.prompt, cancellationToken: new CancellationToken(true)));
        Assert.Null(this.api.Turns);
    }

    /// <summary>Stream usage arrives after the stop event and precedes one terminal update.</summary>
    [Fact]
    public async Task Streaming_reports_deltas_and_final_usage()
    {
        this.api.Updates.Add(Chunk("""{"choices":[{"index":0,"delta":{"content":"a"}}]}"""));
        this.api.Updates.Add(Chunk("""{"choices":[{"index":0,"delta":{},"finish_reason":"stop"}]}"""));
        this.api.Updates.Add(Chunk("""{"choices":[],"usage":{"prompt_tokens":4,"completion_tokens":2,"total_tokens":6}}"""));
        var updates = await this.chat.CompleteStreamingAsync(this.prompt).ToListAsync();
        Assert.Equal([new ChatCompletionUpdate("a", false, "chat"), new ChatCompletionUpdate(string.Empty, true, "chat")], updates);
        Assert.Equal(0.008, this.Span.GetTagItem(InferenceTelemetry.EstimatedCostTag));
    }

    /// <summary>Missing finish or a refusal never reports success.</summary>
    [Fact]
    public async Task Incomplete_and_filtered_streams_fail()
    {
        await Assert.ThrowsAsync<OpenAIProviderException>(() => this.chat.CompleteStreamingAsync(this.prompt).ToListAsync().AsTask());
        this.api.Updates.Add(Chunk("""{"choices":[{"index":0,"delta":{},"finish_reason":"content_filter"}]}"""));
        var error = await Assert.ThrowsAsync<OpenAIRefusalException>(() => this.chat.CompleteStreamingAsync(this.prompt).ToListAsync().AsTask());
        Assert.Equal("content_filter", error.Category);
        this.api.Updates.Clear();
        this.api.Updates.Add(Chunk("""{"choices":[{"index":0,"delta":{"refusal":"private refusal"}}]}"""));
        await Assert.ThrowsAsync<OpenAIRefusalException>(() => this.chat.CompleteStreamingAsync(this.prompt).ToListAsync().AsTask());
        this.api.Reply = ModelReaderWriter.Read<Sdk.ChatCompletion>(BinaryData.FromString("""
            {"choices":[{"index":0,"message":{"role":"assistant","refusal":"private refusal"},"finish_reason":"stop"}]}
            """));
        var refusal = await Assert.ThrowsAsync<OpenAIRefusalException>(() => this.chat.CompleteAsync(this.prompt));
        Assert.Equal("refusal", refusal.Category);
        Assert.Equal(50, this.api.ChatSettings!.MaxOutputTokenCount);
        Assert.Equal(ActivityStatusCode.Error, this.Span.Status);
    }

    /// <summary>SDK messages and inner exceptions cannot escape any operation.</summary>
    [Fact]
    public async Task Failures_are_sanitized()
    {
        var credential = this.services.GetRequiredService<IOptions<OpenAIProviderOptions>>().Value.ApiKey;
        this.api.Error = new InvalidOperationException("private input", new IOException(credential));
        var failures = new[]
        {
            await Assert.ThrowsAsync<OpenAIProviderException>(() => this.chat.CompleteAsync(this.prompt)),
            await Assert.ThrowsAsync<OpenAIProviderException>(() => this.chat.CompleteStreamingAsync(this.prompt).ToListAsync().AsTask()),
            await Assert.ThrowsAsync<OpenAIProviderException>(() => this.embeddings.GenerateAsync(["one"])),
        };
        foreach (var failure in failures)
        {
            Assert.Null(failure.InnerException);
            Assert.DoesNotContain(credential, failure.ToString(), StringComparison.Ordinal);
        }

        this.api.Error = new TaskCanceledException(credential);
        await Assert.ThrowsAsync<TimeoutException>(() => this.chat.CompleteAsync(this.prompt));
    }

    /// <summary>Embedding vectors use response indices and the input rate alone.</summary>
    [Fact]
    public async Task Embeddings_restore_order_and_account_for_usage()
    {
        this.api.Vectors = OpenAIEmbeddingCollection(
            [OpenAIEmbedding(1, [3f, 4f]), OpenAIEmbedding(0, [1f, 2f])],
            "vector",
            EmbeddingTokenUsage(12, 12));
        var result = await this.embeddings.GenerateAsync(["one", "two"], new EmbeddingOptions(2));
        Assert.Equal(2, this.api.EmbeddingSettings!.Dimensions);
        Assert.Equal("one", result[0].Value);
        Assert.Equal(1f, result[0].Vector[0]);
        Assert.Equal(3f, result[1].Vector[0]);
        Assert.Equal(InferenceTelemetry.EmbeddingGenerationActivityName, this.Span.OperationName);
        Assert.Equal(0.006, this.Span.GetTagItem(InferenceTelemetry.EstimatedCostTag));
    }

    /// <summary>Checks each API limit before making a request.</summary>
    [Fact]
    public async Task Batch_limits_are_atomic()
    {
        Assert.Empty(await this.embeddings.GenerateAsync([]));
        await Assert.ThrowsAsync<ArgumentException>(() => this.embeddings.GenerateAsync(["ok", string.Empty]));
        await Assert.ThrowsAsync<ArgumentException>(() => this.embeddings.GenerateAsync(Enumerable.Repeat("a", 2049)));
        await Assert.ThrowsAsync<ArgumentException>(() => this.embeddings.GenerateAsync([string.Concat(Enumerable.Repeat(" hello", 8193))]));
        await Assert.ThrowsAsync<ArgumentException>(() => this.embeddings.GenerateAsync(Enumerable.Repeat(string.Concat(Enumerable.Repeat(" hello", 8000)), 38)));
        await Assert.ThrowsAsync<ArgumentOutOfRangeException>(() => this.embeddings.GenerateAsync(["ok"], new EmbeddingOptions(4)));
        Assert.Null(this.api.Inputs);
    }

    /// <summary>Incomplete or inconsistent SDK batches cannot corrupt vector ordering.</summary>
    [Fact]
    public async Task Malformed_vectors_are_rejected()
    {
        var vector = OpenAIEmbedding(0, [1f, 2f, 3f]);
        this.api.Vectors = OpenAIEmbeddingCollection([vector, vector], "vector", EmbeddingTokenUsage(1, 1));
        await Assert.ThrowsAsync<OpenAIProviderException>(() => this.embeddings.GenerateAsync(["a", "b"]));
        await Assert.ThrowsAsync<OpenAIProviderException>(() => this.embeddings.GenerateAsync(["a"]));
        this.api.Vectors = OpenAIEmbeddingCollection([OpenAIEmbedding(0, [1f])], "vector", EmbeddingTokenUsage(1, 1));
        await Assert.ThrowsAsync<OpenAIProviderException>(() => this.embeddings.GenerateAsync(["a"]));
    }

    /// <summary>Even an error during stream setup or disposal cannot expose its cause.</summary>
    [Fact]
    public static async Task Stream_setup_and_disposal_are_guarded()
    {
        var marker = Guid.NewGuid().ToString();
        var setup = SecretRedaction.Stream<string>(() => throw new IOException(marker), CancellationToken.None);
        var error = await Assert.ThrowsAsync<OpenAIProviderException>(() => setup.ToListAsync().AsTask());
        Assert.DoesNotContain(marker, error.ToString(), StringComparison.Ordinal);
        var stream = SecretRedaction.Stream(() => DisposeFailure(marker), CancellationToken.None);
        var enumerator = stream.GetAsyncEnumerator();
        Assert.True(await enumerator.MoveNextAsync());
        var failure = await Assert.ThrowsAsync<OpenAIProviderException>(() => enumerator.DisposeAsync().AsTask());
        Assert.DoesNotContain(marker, failure.ToString(), StringComparison.Ordinal);
    }

    private static async IAsyncEnumerable<string> DisposeFailure(string marker)
    {
        try
        {
            yield return "partial";
        }
        finally
        {
            await Task.FromException(new IOException(marker));
        }
    }

    private static Sdk.StreamingChatCompletionUpdate Chunk(string json) =>
        ModelReaderWriter.Read<Sdk.StreamingChatCompletionUpdate>(BinaryData.FromString(json))!;

    private static void Configure(OpenAIProviderOptions options)
    {
        options.ApiKey = Guid.NewGuid().ToString();
        options.Models.Add(new OpenAIModelOptions
        {
            ModelId = "chat",
            SupportsStreaming = true,
            SupportedRegions = ["example"],
            MaxContextTokens = 1000,
            DefaultMaxOutputTokens = 50,
            InputCostPerKToken = 1,
            OutputCostPerKToken = 2,
        });
        options.EmbeddingModels.Add(new OpenAIEmbeddingModelOptions
        {
            ModelId = "vector",
            Dimensions = 3,
            SupportsDimensions = true,
            InputCostPerKToken = 0.5m,
        });
    }
}
