using HoneyDrunk.AI.Abstractions.Cost;
using HoneyDrunk.Kernel.Abstractions.Telemetry;
using System.Diagnostics;

namespace HoneyDrunk.AI.Providers.OpenAI;

/// <summary>Starts a Kernel span in the current host scope, with an ActivitySource for standalone hosts.</summary>
internal sealed class InferenceRecorder(ICostLedger ledger, ITelemetryActivityFactory? factory)
{
    private static readonly ActivitySource Source = new("HoneyDrunk.AI");

    internal InferenceCall Start(string operation, string model, decimal inputRate, decimal outputRate = 0)
    {
        var activity = factory?.Start(operation) ?? Source.StartActivity(operation, ActivityKind.Client);
        return new InferenceCall(ledger, activity, model, inputRate, outputRate);
    }
}
