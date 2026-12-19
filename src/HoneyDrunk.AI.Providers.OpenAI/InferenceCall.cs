using HoneyDrunk.AI.Abstractions.Cost;
using HoneyDrunk.AI.Telemetry;
using HoneyDrunk.Kernel.Abstractions.Telemetry;
using System.Diagnostics;

namespace HoneyDrunk.AI.Providers.OpenAI;

/// <summary>Records reported usage even on refusal, cancellation or early stream disposal.</summary>
internal sealed class InferenceCall(ICostLedger ledger, Activity? activity, string model, decimal inputRate, decimal outputRate) : IAsyncDisposable
{
    private readonly long started = Stopwatch.GetTimestamp();

    internal int? Input { get; set; }

    internal int Output { get; set; }

    internal bool Completed { get; set; }

    /// <inheritdoc />
    public async ValueTask DisposeAsync()
    {
        using var span = activity;
        var inputTokens = this.Input ?? 0;
        var cost = ((inputTokens * inputRate) + (this.Output * outputRate)) / 1000m;
        span?.SetTag(InferenceTelemetry.ProviderIdTag, OpenAIModelProvider.Id);
        span?.SetTag(InferenceTelemetry.ModelIdTag, model);
        span?.SetTag(InferenceTelemetry.InputTokensTag, inputTokens);
        span?.SetTag(InferenceTelemetry.OutputTokensTag, this.Output);
        span?.SetTag(InferenceTelemetry.EstimatedCostTag, (double)cost);
        span?.SetTag("honeydrunk.ai.usage_reported", this.Input.HasValue);
        span?.SetTag("honeydrunk.ai.latency_ms", Stopwatch.GetElapsedTime(this.started).TotalMilliseconds);
        span?.SetStatus(this.Completed ? ActivityStatusCode.Ok : ActivityStatusCode.Error);
        var correlation = span?.GetTagItem(TelemetryTags.CorrelationId)?.ToString()
            ?? Activity.Current?.TraceId.ToString() ?? Guid.NewGuid().ToString("N");
        await ledger.RecordAsync(new InferenceCost(OpenAIModelProvider.Id, model, inputTokens, this.Output, cost, correlation), CancellationToken.None).ConfigureAwait(false);
    }
}
