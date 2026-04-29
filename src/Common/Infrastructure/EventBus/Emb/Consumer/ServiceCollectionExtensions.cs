using Amazon.SQS;
using ModularTemplate.Infrastructure.EventBus.EventBridge.Core;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Logging;

namespace ModularTemplate.Infrastructure.EventBus.EventBridge.Consumer;

public static class ServiceCollectionExtensions
{
    public static IServiceCollection AddEventReceiverFactory(
        this IServiceCollection services,
        Action<EventReceiverFactoryConfigurationOptions>? configureOptions = null)
    {
        // Guard: only register once if called from multiple AddEmbConsumerWorker calls.
        if (services.Any(sd => sd.ServiceType == typeof(IEventReceiverFactory)))
        {
            return services;
        }

        var options = new EventReceiverFactoryConfigurationOptions();
        configureOptions?.Invoke(options);

        if (string.IsNullOrWhiteSpace(options.AWSAccountId))
        {
            throw new InvalidOperationException("AWSAccountId is required. Set the AWS_ACCOUNT_ID environment variable.");
        }

        if (string.IsNullOrWhiteSpace(options.AWSRegion))
        {
            throw new InvalidOperationException("AWSRegion is required. Set the AWS_REGION or AWS_DEFAULT_REGION environment variable.");
        }

        services.TryAddSingleton<IAmazonSQS, AmazonSQSClient>();
        services.TryAddSingleton<IAmazonS3ClientFactory, AmazonS3ClientFactory>();

        services.TryAddSingleton<IEventMessageDeserializer>(sp =>
        {
            var logger = sp.GetRequiredService<ILogger<EventMessageDeserializer>>();
            var s3Factory = sp.GetRequiredService<IAmazonS3ClientFactory>();
            return new EventMessageDeserializer(logger, s3Factory, options.AWSRegion!);
        });

        services.TryAddSingleton<IEventReceiverFactory>(sp =>
        {
            var logger = sp.GetRequiredService<ILogger<EventReceiverFactory>>();
            var loggerFactory = sp.GetRequiredService<ILoggerFactory>();
            var sqsClient = sp.GetRequiredService<IAmazonSQS>();
            var deserializer = sp.GetRequiredService<IEventMessageDeserializer>();
            return new EventReceiverFactory(logger, loggerFactory, sqsClient, deserializer, options.AWSAccountId!, options.AWSRegion!);
        });

        return services;
    }
}
