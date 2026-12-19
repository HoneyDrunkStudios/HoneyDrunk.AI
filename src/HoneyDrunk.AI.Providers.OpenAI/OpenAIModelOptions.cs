namespace HoneyDrunk.AI.Providers.OpenAI;

/// <summary>Text chat capabilities and rates from App Configuration.</summary>
public sealed class OpenAIModelOptions
{
    /// <summary>Gets or sets the configured API model identifier.</summary>
    public string ModelId { get; set; } = string.Empty;

    /// <summary>Gets or sets the context size.</summary>
    public int MaxContextTokens { get; set; }

    /// <summary>Gets or sets the default output budget.</summary>
    public int DefaultMaxOutputTokens { get; set; }

    /// <summary>Gets or sets a value indicating whether the model streams text.</summary>
    public bool SupportsStreaming { get; set; }

    /// <summary>Gets or sets a value indicating whether vision is supported (must be false).</summary>
    public bool SupportsVision { get; set; }

    /// <summary>Gets or sets a value indicating whether tools are supported (must be false).</summary>
    public bool SupportsFunctionCalling { get; set; }

    /// <summary>Gets or sets the allowed regions.</summary>
    public string[] SupportedRegions { get; set; } = [];

    /// <summary>Gets or sets the price per thousand input tokens.</summary>
    public decimal InputCostPerKToken { get; set; }

    /// <summary>Gets or sets the price per thousand output tokens.</summary>
    public decimal OutputCostPerKToken { get; set; }
}
