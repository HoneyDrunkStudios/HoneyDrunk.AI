using HoneyDrunk.AI.Abstractions.Chat;

namespace HoneyDrunk.AI.Abstractions.Search;

/// <summary>
/// Completes a chat request with a model that may search the public web first. The answer, the titles and the addresses come from
/// public pages the caller does not control: treat them as untrusted data. The model writes the search words from the whole
/// request, so everything in the messages can reach a search engine.
/// </summary>
public interface IWebSearchClient
{
    /// <summary>Produces one answer, after at most <see cref="WebSearchOptions.MaxSearches"/> searches.</summary>
    /// <param name="messages">The ordered conversation messages.</param>
    /// <param name="options">The search limits.</param>
    /// <param name="cancellationToken">Cancellation token.</param>
    /// <returns>The answer, its sources and what it used.</returns>
    Task<WebSearchCompletion> CompleteAsync(IReadOnlyList<ChatMessage> messages, WebSearchOptions options, CancellationToken cancellationToken = default);
}
