using HoneyDrunk.AI.Abstractions.Cost;
using HoneyDrunk.AI.Abstractions.Providers;
using HoneyDrunk.AI.Cost;
using HoneyDrunk.Kernel.Abstractions.Telemetry;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using OpenAI;
using System.ClientModel;
using System.ClientModel.Primitives;

namespace HoneyDrunk.AI.Providers.OpenAI;

/// <summary>Registers OpenAI alongside other model providers.</summary>
public static class OpenAIServiceCollectionExtensions
{
    /// <summary>Registers validated host settings and a shared SDK client.</summary>
    /// <param name="services">Host service collection.</param>
    /// <param name="configure">Supplies the Vault credential and configured models.</param>
    public static IServiceCollection AddOpenAIModelProvider(this IServiceCollection services, Action<OpenAIProviderOptions> configure)
    {
        ArgumentNullException.ThrowIfNull(services);
        ArgumentNullException.ThrowIfNull(configure);

        services.AddOptions<OpenAIProviderOptions>().Configure(configure).ValidateOnStart();
        services.AddSingleton<IValidateOptions<OpenAIProviderOptions>, OpenAIProviderOptionsValidator>();
        services.TryAddSingleton<ICostLedger, DefaultCostLedger>();
        services.TryAddSingleton<IOpenAIApi>(sp =>
        {
            var options = sp.GetRequiredService<IOptions<OpenAIProviderOptions>>().Value;
            var settings = new OpenAIClientOptions
            {
                RetryPolicy = new ClientRetryPolicy(options.MaxRetries),
                NetworkTimeout = options.Timeout,
                ClientLoggingOptions = new ClientLoggingOptions { EnableLogging = false },
            };
            return new OpenAISdkApi(new OpenAIClient(new ApiKeyCredential(options.ApiKey), settings));
        });

        services.AddTransient<IModelProvider>(sp => new OpenAIModelProvider(
            sp.GetRequiredService<IOptions<OpenAIProviderOptions>>().Value,
            sp.GetRequiredService<IOpenAIApi>(),
            sp.GetService<ILogger<OpenAIModelProvider>>() ?? NullLogger<OpenAIModelProvider>.Instance,
            new InferenceRecorder(sp.GetRequiredService<ICostLedger>(), sp.GetService<ITelemetryActivityFactory>())));
        return services;
    }
}
