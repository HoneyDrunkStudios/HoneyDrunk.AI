namespace HoneyDrunk.AI.Providers.OpenAI;

/// <summary>The service declined or filtered a chat request.</summary>
public sealed class OpenAIRefusalException : Exception
{
    internal OpenAIRefusalException(string modelId, bool filtered)
        : base("OpenAI declined the chat request.")
    {
        this.ModelId = modelId;
        this.Category = filtered ? "content_filter" : "refusal";
    }

    /// <summary>Gets the configured model.</summary>
    public string ModelId { get; }

    /// <summary>Gets the refusal category without the generated text.</summary>
    public string Category { get; }
}
