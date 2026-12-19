namespace HoneyDrunk.AI.Providers.OpenAI;

/// <summary>A sanitized provider error. No response body or original exception is retained.</summary>
public sealed class OpenAIProviderException : Exception
{
    internal OpenAIProviderException(int? status = null)
        : base("OpenAI request failed or returned an invalid response.")
    {
        this.Status = status;
    }

    /// <summary>Gets the HTTP status when supplied by the service.</summary>
    public int? Status { get; }
}
