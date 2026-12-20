using Anthropic.Models.Messages;
using HoneyDrunk.AI.Abstractions.Chat;
using HoneyDrunk.AI.Abstractions.Search;
using System.Text;

namespace HoneyDrunk.AI.Providers.Anthropic;

/// <summary>Maps Anthropic Messages responses to provider-neutral chat completions.</summary>
internal static class AnthropicResponseMapper
{
    private const string RefusalStopReason = "refusal";
    private const string MaxTokensStopReason = "max_tokens";
    private const string EndTurnStopReason = "end_turn";

    /// <summary>Maps a response. Only text blocks become content.</summary>
    /// <param name="response">The API response.</param>
    /// <returns>The completion, and whether the output was cut off at the token limit.</returns>
    /// <exception cref="AnthropicRefusalException">The model declined the request.</exception>
    public static (ChatCompletion completion, bool truncated) ToCompletion(Message response)
    {
        ArgumentNullException.ThrowIfNull(response);
        var modelId = response.Model.Raw();
        var stopReason = StopReason(response);
        if (stopReason == RefusalStopReason)
        {
            throw new AnthropicRefusalException(modelId, RefusalCategory(response.StopDetails));
        }

        var text = string.Concat(response.Content
            .Select(block => block.TryPickText(out var textBlock) ? textBlock : null)
            .OfType<TextBlock>()
            .Select(textBlock => textBlock.Text));

        var completion = new ChatCompletion(
            new ChatMessage(ChatRole.Assistant, text),
            modelId,
            checked((int)response.Usage.InputTokens),
            checked((int)response.Usage.OutputTokens));
        return (completion, stopReason == MaxTokensStopReason);
    }

    /// <summary>
    /// Maps a response to a request that offered web search. The answer is the text after the last search result, so the model's
    /// words about searching are left out. Sources are the result blocks the API returned, never addresses the model wrote.
    /// </summary>
    /// <param name="response">The API response.</param>
    /// <returns>The answer, its sources and its usage.</returns>
    /// <exception cref="AnthropicRefusalException">The model declined the request.</exception>
    public static WebSearchCompletion ToWebSearchCompletion(Message response)
    {
        ArgumentNullException.ThrowIfNull(response);
        var modelId = response.Model.Raw();
        var stopReason = StopReason(response);
        if (stopReason == RefusalStopReason)
        {
            throw new AnthropicRefusalException(modelId, RefusalCategory(response.StopDetails));
        }

        var answer = new StringBuilder();
        var found = new List<(Uri address, string title)>();
        var seen = new HashSet<Uri>();
        var cited = new HashSet<Uri>();
        foreach (var block in response.Content)
        {
            if (block.TryPickText(out var text))
            {
                answer.Append(text.Text);
                AddCited(text, cited);
            }
            else if (block.TryPickWebSearchToolResult(out var result))
            {
                answer.Clear();
                if (result.Content.TryPickWebSearchResultBlocks(out var pages))
                {
                    found.AddRange(pages
                        .Select(page => (address: WebAddress(page.Url), title: page.Title))
                        .Where(page => page.address is not null && seen.Add(page.address))
                        .Select(page => (page.address!, page.title)));
                }
            }
        }

        return new WebSearchCompletion(
            new ChatMessage(ChatRole.Assistant, answer.ToString()),
            modelId,
            [.. found.Select(page => new WebSource(page.address, page.title, cited.Contains(page.address)))],
            checked((int)(response.Usage.ServerToolUse?.WebSearchRequests ?? 0)),
            stopReason == EndTurnStopReason,
            checked((int)response.Usage.InputTokens),
            checked((int)response.Usage.OutputTokens));
    }

    /// <summary>Reads the refusal category from stop details, if the API sent one.</summary>
    /// <param name="details">The stop details.</param>
    /// <returns>The category's wire value, or <see langword="null"/>.</returns>
    internal static string? RefusalCategory(RefusalStopDetails? details) => details?.Category?.Raw();

    private static string? StopReason(Message response) => response.StopReason?.Raw();

    private static void AddCited(TextBlock text, HashSet<Uri> cited)
    {
        foreach (var citation in text.Citations ?? [])
        {
            if (citation.TryPickCitationsWebSearchResultLocation(out var location) && WebAddress(location.Url) is { } address)
            {
                cited.Add(address);
            }
        }
    }

    // Only an absolute http or https address is a web page; anything else a result holds is dropped.
    private static Uri? WebAddress(string? url) =>
        Uri.TryCreate(url, UriKind.Absolute, out var address) && (address.Scheme == Uri.UriSchemeHttps || address.Scheme == Uri.UriSchemeHttp) ? address : null;
}
