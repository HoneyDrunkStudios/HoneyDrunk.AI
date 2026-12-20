namespace HoneyDrunk.AI.Abstractions.Search;

/// <summary>
/// A model provider whose models can search the public web while they answer. A provider that can do this implements it beside
/// <see cref="Providers.IModelProvider"/>; one that cannot does not implement it.
/// </summary>
public interface IWebSearchProvider
{
    /// <summary>Gets a web search client for a model.</summary>
    /// <param name="modelId">The model identifier.</param>
    /// <returns>The web search client.</returns>
    IWebSearchClient GetWebSearchClient(string modelId);
}
