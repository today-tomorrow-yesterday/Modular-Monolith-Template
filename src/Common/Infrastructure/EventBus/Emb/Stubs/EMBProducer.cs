// Placeholder types for ModularTemplate.Infrastructure.EventBus.EventBridge.Producer.
// Delete this file and add the real producer source code when available.

using ModularTemplate.Infrastructure.EventBus.EventBridge.Contracts;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;

namespace ModularTemplate.Infrastructure.EventBus.EventBridge.Producer;

public static class EventBridgeProducerExtensions
{
    public static IServiceCollection AddEmbProducer(
        this IServiceCollection services, string costCenter, string eventBus)
    {
        services.AddSingleton<IEventBridgeProducer, StubEventBridgeProducer>();
        return services;
    }
}

internal sealed class StubEventBridgeProducer(ILogger<StubEventBridgeProducer> logger) : IEventBridgeProducer
{
    public Task SendEventAsync<T>(string source, string detailType, EventMessage<T> message)
    {
        logger.LogError(
            "StubEventBridgeProducer: event {DetailType} from {Source} was NOT published. Replace this stub with the real IEventBridgeProducer source before deploying.",
            detailType, source);
        return Task.CompletedTask;
    }
}
