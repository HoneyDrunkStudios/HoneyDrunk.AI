using Microsoft.Extensions.Options;

namespace HoneyDrunk.AI.Providers.OpenAI;

/// <summary>Reject incomplete or unsafe host settings before first use.</summary>
internal sealed class OpenAIProviderOptionsValidator : IValidateOptions<OpenAIProviderOptions>
{
    /// <inheritdoc />
    public ValidateOptionsResult Validate(string? name, OpenAIProviderOptions options)
    {
        if (string.IsNullOrWhiteSpace(options.ApiKey) || options.ApiKey.Any(char.IsWhiteSpace))
        {
            return ValidateOptionsResult.Fail("OpenAI requires an API key without whitespace.");
        }

        if (options.Models.Count + options.EmbeddingModels.Count == 0)
        {
            return ValidateOptionsResult.Fail("Configure at least one OpenAI model.");
        }

        if (options.MaxRetries < 0 || options.Timeout <= TimeSpan.Zero)
        {
            return ValidateOptionsResult.Fail("OpenAI retries must be nonnegative and timeout must be positive.");
        }

        var ids = new HashSet<string>(StringComparer.Ordinal);
        bool ValidId(string id) => !string.IsNullOrWhiteSpace(id) && !id.Any(char.IsWhiteSpace)
            && !id.Contains(options.ApiKey, StringComparison.Ordinal) && ids.Add(id);

        var chat = ValidateChat(options.Models, ValidId);
        return chat.Failed ? chat : ValidateEmbeddings(options.EmbeddingModels, ValidId);
    }

    private static ValidateOptionsResult ValidateChat(IEnumerable<OpenAIModelOptions> models, Func<string, bool> validId)
    {
        foreach (var model in models)
        {
            if (model is null || !validId(model.ModelId) || !ValidChatSettings(model))
            {
                return ValidateOptionsResult.Fail("OpenAI chat needs a unique ID, regions, valid context and output limits and two positive rates.");
            }

            if (model.SupportsVision || model.SupportsFunctionCalling)
            {
                return ValidateOptionsResult.Fail("OpenAI only supports text. Disable vision and tool calling.");
            }
        }

        return ValidateOptionsResult.Success;
    }

    private static ValidateOptionsResult ValidateEmbeddings(IEnumerable<OpenAIEmbeddingModelOptions> models, Func<string, bool> validId)
    {
        foreach (var model in models)
        {
            if (model is null || !validId(model.ModelId) || model.Dimensions < 1 || !ValidRate(model.InputCostPerKToken))
            {
                return ValidateOptionsResult.Fail("OpenAI embeddings need a unique ID, positive dimensions and a positive input rate.");
            }
        }

        return ValidateOptionsResult.Success;
    }

    private static bool ValidChatSettings(OpenAIModelOptions model) =>
        model.SupportedRegions is not null && model.DefaultMaxOutputTokens > 0 &&
        model.MaxContextTokens >= model.DefaultMaxOutputTokens &&
        ValidRate(model.InputCostPerKToken) && ValidRate(model.OutputCostPerKToken);

    // Keep both token products and their sum representable in the decimal ledger.
    private static bool ValidRate(decimal rate) => rate > 0 && rate <= decimal.MaxValue / (2m * int.MaxValue);
}
