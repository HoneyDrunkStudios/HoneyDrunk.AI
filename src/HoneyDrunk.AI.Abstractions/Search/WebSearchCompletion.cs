using HoneyDrunk.AI.Abstractions.Chat;

namespace HoneyDrunk.AI.Abstractions.Search;

/// <summary>An answer a model gave after searching the public web.</summary>
/// <param name="Message">The assistant message: the text written after the last search.</param>
/// <param name="ModelId">The model that produced the answer.</param>
/// <param name="Sources">The pages the searches returned, each address once, in the order they were returned.</param>
/// <param name="SearchCount">The searches the provider counted and bills.</param>
/// <param name="IsComplete">Whether the model finished; <see langword="false"/> when it was cut off at a limit or paused.</param>
/// <param name="InputTokens">Input tokens, the search results the model read included.</param>
/// <param name="OutputTokens">Output tokens.</param>
public sealed record WebSearchCompletion(
    ChatMessage Message,
    string ModelId,
    IReadOnlyList<WebSource> Sources,
    int SearchCount,
    bool IsComplete,
    int InputTokens = 0,
    int OutputTokens = 0);
