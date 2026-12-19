using HoneyDrunk.AI.Abstractions.Chat;
using HoneyDrunk.AI.Abstractions.Providers;
using Microsoft.Extensions.DependencyInjection;
using Xunit;

namespace HoneyDrunk.AI.Providers.OpenAI.Tests;

/// <summary>One explicitly authorized, billable completion outside CI.</summary>
public sealed class OpenAILiveSmokeTests
{
    private const string ModelVariable = "HONEYDRUNK_AI_OPENAI_LIVE_MODEL";

    /// <summary>Checks a short response and reported usage.</summary>
    [LiveFact]
    public static async Task Live_completion_round_trip()
    {
        var model = Environment.GetEnvironmentVariable(ModelVariable)!;
        using var host = new ServiceCollection().AddOpenAIModelProvider(options =>
        {
            options.ApiKey = Environment.GetEnvironmentVariable("OPENAI_API_KEY")!;

            // Example limits and rates for this smoke fixture only. These are not vendor prices.
            options.Models.Add(new OpenAIModelOptions
            {
                ModelId = model,
                MaxContextTokens = 1024,
                DefaultMaxOutputTokens = 128,
                InputCostPerKToken = 1,
                OutputCostPerKToken = 1,
            });
        }).BuildServiceProvider();
        var client = host.GetRequiredService<IModelProvider>().GetChatClient(model);
        var result = await client.CompleteAsync([new ChatMessage(ChatRole.User, "Reply with the word pong.")]);
        Assert.False(string.IsNullOrWhiteSpace(result.Message.Content));
        Assert.True(result.InputTokens > 0 && result.OutputTokens > 0);
    }

    private sealed class LiveFactAttribute : FactAttribute
    {
        public LiveFactAttribute()
        {
            if (Environment.GetEnvironmentVariable("CI") is not null ||
                Environment.GetEnvironmentVariable("GITHUB_ACTIONS") is not null ||
                Environment.GetEnvironmentVariable("HONEYDRUNK_AI_OPENAI_LIVE") != "1" ||
                string.IsNullOrWhiteSpace(Environment.GetEnvironmentVariable("OPENAI_API_KEY")) ||
                string.IsNullOrWhiteSpace(Environment.GetEnvironmentVariable(ModelVariable)))
            {
                this.Skip = "Paid OpenAI smoke test requires explicit local opt-in, a key and a chat model.";
            }
        }
    }
}
