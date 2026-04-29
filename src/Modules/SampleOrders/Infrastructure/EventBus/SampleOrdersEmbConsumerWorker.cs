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
        receiver.RegisterEventHandler<JsonElement>("mt.sampleSales.productCreated", Dispatch);
        receiver.RegisterEventHandler<JsonElement>("mt.sampleSales.productUpdated", Dispatch);
        receiver.RegisterEventHandler<JsonElement>("mt.sampleShipments.shipmentDispatched", Dispatch);
        receiver.RegisterEventHandler<JsonElement>("mt.sampleShipments.shipmentDelivered", Dispatch);
    }
}
