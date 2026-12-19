using OpenAI;
using OpenAI.Chat;
using System.ClientModel;
using System.ClientModel.Primitives;
using System.Net;
using System.Text;
using System.Text.Json;
using Xunit;

namespace HoneyDrunk.AI.Providers.OpenAI.Tests;

/// <summary>Checks the real SDK serializer against an in-process transport with no network access.</summary>
public sealed class SdkTransportTests
{
    /// <summary>Streaming requests include usage and preserve the output cap.</summary>
    [Fact]
    public static async Task Streaming_requests_usage()
    {
        using var handler = new LocalHandler();
        using var http = new HttpClient(handler);
        var options = new OpenAIClientOptions { Transport = new HttpClientPipelineTransport(http) };
        var api = new OpenAISdkApi(new OpenAIClient(new ApiKeyCredential(Guid.NewGuid().ToString()), options));
        var stream = api.StreamAsync("example", [new UserChatMessage("hello")], new ChatCompletionOptions { MaxOutputTokenCount = 12 }, CancellationToken.None);
        var updates = await stream.ToListAsync();
        Assert.Equal(5, updates[^1].Usage.InputTokenCount);
        using var request = JsonDocument.Parse(handler.Body);
        Assert.True(request.RootElement.GetProperty("stream_options").GetProperty("include_usage").GetBoolean());
        Assert.Equal(12, request.RootElement.GetProperty("max_completion_tokens").GetInt32());
    }

    private sealed class LocalHandler : HttpMessageHandler
    {
        internal string Body { get; private set; } = string.Empty;

        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            this.Body = await request.Content!.ReadAsStringAsync(cancellationToken);
            const string Events = """
                data: {"choices":[{"index":0,"delta":{},"finish_reason":"stop"}]}

                data: {"choices":[],"usage":{"prompt_tokens":5,"completion_tokens":1,"total_tokens":6}}

                data: [DONE]


                """;
            return new HttpResponseMessage(HttpStatusCode.OK) { Content = new StringContent(Events, Encoding.UTF8, "text/event-stream") };
        }
    }
}
