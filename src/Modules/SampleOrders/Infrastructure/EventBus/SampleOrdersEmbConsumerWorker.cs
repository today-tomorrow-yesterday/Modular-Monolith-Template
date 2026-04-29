using System.Text.Json;
using ModularTemplate.Infrastructure.EventBus.EventBridge.Consumer;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using ModularTemplate.Infrastructure.EventBus.Emb;

namespace Modules.SampleOrders.Infrastructure.EventBus;

internal sealed class SampleOrdersEmbConsumerWorker(
    IEventReceiverFactory receiverFactory,
    IServiceScopeFactory scopeFactory,
    IOptions<EmbConsumerOptions> options,
    ILogger<SampleOrdersEmbConsumerWorker> logger)
    : EmbConsumerWorkerBase(receiverFactory, scopeFactory, options, logger)
{
    protected override void RegisterHandlers(IEventReceiver receiver)
    {
        // Register a handler for each integration event this module subscribes to.
        // The detail-type string must match the [EventDetailType] on the integration event record
        // AND the EventBridge rule pattern that routes events into this module's SQS queue.
        // Tip: use IntegrationEvent.GetDetailType(typeof(YourEvent)) to read the attribute.

        receiver.RegisterEventHandler<JsonElement>(
            "mt.sampleSales.productCreated",
            Dispatch);
    }
}
