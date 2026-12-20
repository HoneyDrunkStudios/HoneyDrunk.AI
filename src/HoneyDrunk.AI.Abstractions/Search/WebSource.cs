namespace HoneyDrunk.AI.Abstractions.Search;

/// <summary>One public page a search returned. Its title is untrusted text.</summary>
/// <param name="Address">The page's absolute http or https address, as the provider reported it, not as the model wrote it.</param>
/// <param name="Title">The page's title.</param>
/// <param name="IsCited">Whether the answer cites the page.</param>
public sealed record WebSource(Uri Address, string Title, bool IsCited);
