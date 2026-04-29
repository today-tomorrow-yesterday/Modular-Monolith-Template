using ModularTemplate.Infrastructure.EventBus.EventBridge.Contracts;
using Microsoft.Extensions.Options;
using ModularTemplate.Application.EventBus;

namespace ModularTemplate.Infrastructure.EventBus.Emb;

/// <summary>
/// EventBridge consumer library implementation of IEventBus that wraps IEventBridgeProducer
/// from ModularTemplate.Infrastructure.EventBus.EventBridge.
/// </summary>
/// <remarks>
/// Uses <see cref="EventDetailTypeAttribute"/> to resolve a friendly detail-type
/// (e.g., "mt.sales.deliveryAddressCreated"); falls back to AssemblyQualifiedName
/// for undecorated events.
/// </remarks>
internal sealed class EmbEventBus(
    IEventBridgeProducer producer,
    IOptions<EmbProducerOptions> settings) : IEventBus
{
    private readonly EmbProducerOptions _settings = settings.Value;

    public async Task PublishAsync<T>(T integrationEvent, CancellationToken cancellationToken = default)
        where T : IIntegrationEvent
    {
        var detailType = IntegrationEvent.GetDetailType(typeof(T));

        var embMessage = new EventMessage<T>
        {
            Data = integrationEvent,
            Metadata = new EventMessageMetadata
            {
                MessageId = Guid.CreateVersion7().ToString(),
                EventType = detailType,
                ForwardToEmb = false,
                Reporter = _settings.Reporter,
                Environment = System.Environment.GetEnvironmentVariable("ASPNETCORE_ENVIRONMENT")
            }
        };

        await producer.SendEventAsync(
            _settings.EventSource,
            detailType,
            embMessage);
    }
}
