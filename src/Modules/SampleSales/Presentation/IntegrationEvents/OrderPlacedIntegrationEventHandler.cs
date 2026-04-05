using Microsoft.Extensions.Logging;
using Modules.SampleOrders.IntegrationEvents;
using Modules.SampleSales.Domain.OrdersCache;
using ModularTemplate.Application.Caching;
using ModularTemplate.Application.EventBus;
using ModularTemplate.Domain;

namespace Modules.SampleSales.Presentation.IntegrationEvents;

internal sealed class OrderPlacedIntegrationEventHandler(
    ICacheWriteScope cacheWriteScope,
    IOrderCacheWriter orderCacheWriter,
    IDateTimeProvider dateTimeProvider,
    ILogger<OrderPlacedIntegrationEventHandler> logger)
    : IntegrationEventHandler<OrderPlacedIntegrationEvent>
{
    public override async Task HandleAsync(
        OrderPlacedIntegrationEvent integrationEvent,
        CancellationToken cancellationToken = default)
    {
        using var _ = cacheWriteScope.AllowWrites();

        logger.LogInformation(
            "Processing OrderPlaced: OrderId={OrderId}, CustomerId={CustomerId}",
            integrationEvent.OrderId,
            integrationEvent.CustomerId);

        var orderCache = new OrderCache
        {
            RefOrderId = integrationEvent.OrderId,
            RefCustomerId = integrationEvent.CustomerId,
            TotalPrice = integrationEvent.TotalPrice,
            Currency = integrationEvent.Currency,
            Status = integrationEvent.Status,
            OrderedAtUtc = integrationEvent.OrderedAtUtc,
            LastSyncedAtUtc = dateTimeProvider.UtcNow
        };

        await orderCacheWriter.UpsertAsync(orderCache, cancellationToken);
    }
}
