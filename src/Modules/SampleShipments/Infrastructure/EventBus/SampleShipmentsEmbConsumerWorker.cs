using System.Text.Json;
using ModularTemplate.Infrastructure.EventBus.EventBridge.Consumer;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using ModularTemplate.Infrastructure.EventBus.Emb;

namespace Modules.SampleShipments.Infrastructure.EventBus;

internal sealed class SampleShipmentsEmbConsumerWorker(
    IEventReceiverFactory receiverFactory,
    IServiceScopeFactory scopeFactory,
    IOptions<EmbConsumerOptions> options,
    ILogger<SampleShipmentsEmbConsumerWorker> logger)
    : EmbConsumerWorkerBase(receiverFactory, scopeFactory, options, logger)
{
    protected override void RegisterHandlers(IEventReceiver receiver)
    {
        receiver.RegisterEventHandler<JsonElement>(
            "mt.sampleOrders.orderPlaced",
            Dispatch);
    }
}
