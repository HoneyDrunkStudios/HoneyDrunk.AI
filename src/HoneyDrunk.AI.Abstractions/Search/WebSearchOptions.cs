namespace HoneyDrunk.AI.Abstractions.Search;

/// <summary>Limits for one web search request.</summary>
/// <param name="MaxSearches">The most searches the model may run; at least 1. Providers bill each search.</param>
/// <param name="MaxOutputTokens">Optional maximum output tokens.</param>
/// <param name="AllowedDomains">Optional domains the results may come from, without a scheme. Not together with <paramref name="BlockedDomains"/>.</param>
/// <param name="BlockedDomains">Optional domains the results never come from, without a scheme. Not together with <paramref name="AllowedDomains"/>.</param>
public sealed record WebSearchOptions(
    int MaxSearches,
    int? MaxOutputTokens = null,
    IReadOnlyList<string>? AllowedDomains = null,
    IReadOnlyList<string>? BlockedDomains = null);
