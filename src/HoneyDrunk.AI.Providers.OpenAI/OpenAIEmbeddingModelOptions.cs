namespace HoneyDrunk.AI.Providers.OpenAI;

/// <summary>Embedding capabilities and rate from App Configuration.</summary>
public sealed class OpenAIEmbeddingModelOptions
{
    /// <summary>Gets or sets the configured API model identifier.</summary>
    public string ModelId { get; set; } = string.Empty;

    /// <summary>Gets or sets the expected vector length.</summary>
    public int Dimensions { get; set; }

    /// <summary>Gets or sets a value indicating whether to request a configurable vector length.</summary>
    public bool SupportsDimensions { get; set; }

    /// <summary>Gets or sets the price per thousand input tokens.</summary>
    public decimal InputCostPerKToken { get; set; }
}
