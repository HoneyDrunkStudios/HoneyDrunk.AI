using HoneyDrunk.Kernel.Abstractions.Context;
using HoneyDrunk.Kernel.Abstractions.Telemetry;
using System.Diagnostics;

namespace HoneyDrunk.AI.Providers.OpenAI.Tests;

/// <summary>Captures the span produced in one request scope.</summary>
internal sealed class TestActivities : ITelemetryActivityFactory
{
    internal Activity? Last { get; private set; }

    /// <inheritdoc />
    public Activity Start(string name, IReadOnlyDictionary<string, object?>? additionalTags = null)
    {
        this.Last = new Activity(name);
        this.Last.SetTag(TelemetryTags.CorrelationId, "operation").Start();
        return this.Last;
    }

    /// <inheritdoc />
    public Activity StartExplicit(string name, IGridContext gridContext, IOperationContext? operationContext = null, IReadOnlyDictionary<string, object?>? additionalTags = null) =>
        throw new NotSupportedException();
}
