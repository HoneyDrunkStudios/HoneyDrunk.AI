namespace HoneyDrunk.AI.Providers.OpenAI;

/// <summary>OpenAI settings supplied by the host.</summary>
public sealed class OpenAIProviderOptions
{
    /// <summary>Gets or sets the credential from Vault.</summary>
    public string ApiKey { get; set; } = string.Empty;

    /// <summary>Gets the chat models.</summary>
    public IList<OpenAIModelOptions> Models { get; } = [];

    /// <summary>Gets the embedding models.</summary>
    public IList<OpenAIEmbeddingModelOptions> EmbeddingModels { get; } = [];

    /// <summary>Gets or sets the allowed SDK retries (zero by default).</summary>
    public int MaxRetries { get; set; }

    /// <summary>Gets or sets the optional network timeout.</summary>
    public TimeSpan? Timeout { get; set; }
}
