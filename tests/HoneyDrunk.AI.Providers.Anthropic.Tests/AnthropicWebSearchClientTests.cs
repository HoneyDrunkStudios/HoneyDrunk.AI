using HoneyDrunk.AI.Abstractions.Chat;
using HoneyDrunk.AI.Abstractions.Search;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using Xunit;

namespace HoneyDrunk.AI.Providers.Anthropic.Tests;

/// <summary>Web search client behavior over a fake Messages API.</summary>
public sealed class AnthropicWebSearchClientTests
{
    private const string Searched = """
        {"id":"msg_1","type":"message","role":"assistant","model":"test-model-a",
         "content":[
          {"type":"text","text":"I'll search for that."},
          {"type":"server_tool_use","id":"srvtoolu_1","name":"web_search","input":{"query":"low poly art"}},
          {"type":"web_search_tool_result","tool_use_id":"srvtoolu_1","content":[
            {"type":"web_search_result","url":"https://one.example/a","title":"One","encrypted_content":"x","page_age":null},
            {"type":"web_search_result","url":"https://two.example/b","title":"Two","encrypted_content":"x","page_age":null},
            {"type":"web_search_result","url":"https://one.example/a","title":"One again","encrypted_content":"x","page_age":null},
            {"type":"web_search_result","url":"javascript:alert(1)","title":"Bad","encrypted_content":"x","page_age":null},
            {"type":"web_search_result","url":"not an address","title":"Worse","encrypted_content":"x","page_age":null}]},
          {"type":"text","text":"Low poly art "},
          {"type":"text","text":"uses few polygons.","citations":[
            {"type":"web_search_result_location","url":"https://two.example/b","title":"Two","encrypted_index":"i","cited_text":"few polygons"}]}],
         "stop_reason":"end_turn","stop_sequence":null,
         "usage":{"input_tokens":6039,"output_tokens":931,"server_tool_use":{"web_search_requests":2,"web_fetch_requests":0}}}
        """;

    private static readonly AnthropicModelOptions Model = new() { ModelId = "test-model-a", MaxContextTokens = 200000, DefaultMaxOutputTokens = 1024 };

    private static readonly IReadOnlyList<ChatMessage> Question = [new ChatMessage(ChatRole.System, "Be brief."), new ChatMessage(ChatRole.User, "low poly art")];

    /// <summary>The request offers the web search tool alone, called directly, with the caller's limits.</summary>
    [Fact]
    public async Task The_request_carries_the_web_search_tool_and_its_limits()
    {
        var api = new FakeMessagesApi { NextMessage = Fixtures.Message(Searched) };

        await Client(api).CompleteAsync(Question, new WebSearchOptions(3, 700, BlockedDomains: ["spam.example"]));

        var request = Assert.Single(api.Requests);
        Assert.Equal(700, request.MaxTokens);
        var tool = Assert.Single(request.Tools!);
        Assert.True(tool.TryPickWebSearchTool20250305(out var search));
        Assert.Equal(3, search.MaxUses);
        Assert.Equal(["spam.example"], search.BlockedDomains!);
        Assert.Null(search.AllowedDomains);
        Assert.Contains("Be brief.", request.ToString(), StringComparison.Ordinal);
    }

    /// <summary>The answer is the text after the last search, without the model's words about searching.</summary>
    [Fact]
    public async Task The_answer_is_the_text_written_after_the_last_search()
    {
        var completion = await AskAsync(Searched);

        Assert.Equal("Low poly art uses few polygons.", completion.Message.Content);
        Assert.Equal(ChatRole.Assistant, completion.Message.Role);
        Assert.True(completion.IsComplete);
    }

    /// <summary>Sources come from the search results, each address once, web addresses only, with the cited ones marked.</summary>
    [Fact]
    public async Task Sources_are_the_returned_web_pages_with_the_cited_ones_marked()
    {
        var completion = await AskAsync(Searched);

        Assert.Equal(
            [new WebSource(new Uri("https://one.example/a"), "One", false), new WebSource(new Uri("https://two.example/b"), "Two", true)],
            completion.Sources);
    }

    /// <summary>A page cited only in text written before a later search is not cited: that text is not part of the answer.</summary>
    [Fact]
    public async Task A_page_cited_only_before_the_last_search_is_not_marked()
    {
        const string response = """
            {"id":"msg_1","type":"message","role":"assistant","model":"test-model-a","stop_reason":"end_turn","stop_sequence":null,
             "content":[
              {"type":"web_search_tool_result","tool_use_id":"srvtoolu_1","caller":{"type":"direct"},"content":[{"type":"web_search_result","url":"https://one.example/a","title":"One","encrypted_content":"x","page_age":null}]},
              {"type":"text","text":"An early note.","citations":[{"type":"web_search_result_location","url":"https://one.example/a","title":"One","encrypted_index":"x","cited_text":"early"}]},
              {"type":"web_search_tool_result","tool_use_id":"srvtoolu_2","caller":{"type":"direct"},"content":[{"type":"web_search_result","url":"https://two.example/b","title":"Two","encrypted_content":"x","page_age":null}]},
              {"type":"text","text":"The answer.","citations":[{"type":"web_search_result_location","url":"https://two.example/b","title":"Two","encrypted_index":"x","cited_text":"late"}]}],
             "usage":{"input_tokens":10,"output_tokens":5,"server_tool_use":{"web_search_requests":2,"web_fetch_requests":0}}}
            """;

        var completion = await AskAsync(response);

        Assert.Equal("The answer.", completion.Message.Content);
        Assert.Equal(
            [new WebSource(new Uri("https://one.example/a"), "One", false), new WebSource(new Uri("https://two.example/b"), "Two", true)],
            completion.Sources);
    }

    /// <summary>The tokens and the searches the API billed are carried across, so a caller can price the call.</summary>
    [Fact]
    public async Task Usage_holds_the_tokens_and_the_billed_searches()
    {
        var completion = await AskAsync(Searched);

        Assert.Equal(6039, completion.InputTokens);
        Assert.Equal(931, completion.OutputTokens);
        Assert.Equal(2, completion.SearchCount);
        Assert.Equal("test-model-a", completion.ModelId);
    }

    /// <summary>A search that failed gives no source; an answer without a search counts none.</summary>
    [Fact]
    public async Task A_failed_search_and_no_search_give_no_source()
    {
        var failed = await AskAsync("""
            {"id":"msg_1","type":"message","role":"assistant","model":"test-model-a",
             "content":[
              {"type":"server_tool_use","id":"srvtoolu_1","name":"web_search","input":{"query":"q"}},
              {"type":"web_search_tool_result","tool_use_id":"srvtoolu_1","content":{"type":"web_search_tool_result_error","error_code":"unavailable"}},
              {"type":"text","text":"I could not search."}],
             "stop_reason":"end_turn","stop_sequence":null,
             "usage":{"input_tokens":10,"output_tokens":5,"server_tool_use":{"web_search_requests":0,"web_fetch_requests":0}}}
            """);
        var none = await new AnthropicWebSearchClient("test-model-a", Model, new FakeMessagesApi { NextMessage = Fixtures.TextMessage("From memory.") }, new ListLogger())
            .CompleteAsync(Question, new WebSearchOptions(1));

        Assert.Empty(failed.Sources);
        Assert.Equal(0, failed.SearchCount);
        Assert.Equal("I could not search.", failed.Message.Content);
        Assert.Empty(none.Sources);
        Assert.Equal(0, none.SearchCount);
        Assert.Equal("From memory.", none.Message.Content);
    }

    /// <summary>An answer cut off at the token limit, or paused, is returned as not complete and logged once, with no web text in the log.</summary>
    /// <param name="stopReason">The stop reason.</param>
    [Theory]
    [InlineData("max_tokens")]
    [InlineData("pause_turn")]
    public async Task An_unfinished_answer_is_marked_and_logged(string stopReason)
    {
        var logger = new ListLogger();
        var api = new FakeMessagesApi { NextMessage = Fixtures.Message(Searched.Replace("end_turn", stopReason, StringComparison.Ordinal)) };

        var completion = await new AnthropicWebSearchClient("test-model-a", Model, api, logger).CompleteAsync(Question, new WebSearchOptions(2));

        Assert.False(completion.IsComplete);
        Assert.Equal(2, completion.SearchCount);
        var entry = Assert.Single(logger.Entries);
        Assert.Equal(LogLevel.Warning, entry.level);
        Assert.DoesNotContain("poly", entry.message, StringComparison.OrdinalIgnoreCase);
    }

    /// <summary>A refusal is the provider's refusal exception, as in chat.</summary>
    [Fact]
    public async Task A_refusal_throws()
    {
        var api = new FakeMessagesApi { NextMessage = Fixtures.RefusalMessage("cyber") };

        var error = await Assert.ThrowsAsync<AnthropicRefusalException>(() => Client(api).CompleteAsync(Question, new WebSearchOptions(1)));

        Assert.Equal("cyber", error.Category);
    }

    /// <summary>Limits that make no sense are refused before any request.</summary>
    [Fact]
    public async Task Impossible_limits_send_no_request()
    {
        var api = new FakeMessagesApi { NextMessage = Fixtures.Message(Searched) };
        var client = Client(api);

        await Assert.ThrowsAsync<ArgumentOutOfRangeException>(() => client.CompleteAsync(Question, new WebSearchOptions(0)));
        await Assert.ThrowsAsync<ArgumentException>(() => client.CompleteAsync(Question, new WebSearchOptions(1, AllowedDomains: ["a.example"], BlockedDomains: ["b.example"])));
        await Assert.ThrowsAsync<ArgumentNullException>(() => client.CompleteAsync(Question, null!));

        Assert.Empty(api.Requests);
    }

    /// <summary>The provider offers web search for a configured model and refuses one that is not configured.</summary>
    [Fact]
    public async Task The_provider_offers_web_search_for_configured_models_only()
    {
        var options = new AnthropicProviderOptions { ApiKey = "unit-test-key" };
        options.Models.Add(Model);
        IWebSearchProvider provider = new AnthropicModelProvider(Options.Create(options), new FakeMessagesApi { NextMessage = Fixtures.Message(Searched) }, NullLoggerFactory.Instance);

        var completion = await provider.GetWebSearchClient("test-model-a").CompleteAsync(Question, new WebSearchOptions(1));

        Assert.Equal(2, completion.Sources.Count);
        Assert.Throws<ArgumentException>(() => provider.GetWebSearchClient("not-configured"));
    }

    private static AnthropicWebSearchClient Client(FakeMessagesApi api) => new("test-model-a", Model, api, new ListLogger());

    private static Task<WebSearchCompletion> AskAsync(string response) =>
        Client(new FakeMessagesApi { NextMessage = Fixtures.Message(response) }).CompleteAsync(Question, new WebSearchOptions(3));
}
