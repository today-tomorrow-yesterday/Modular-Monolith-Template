using Microsoft.Extensions.Logging;
using Modules.SampleOrders.IntegrationEvents;
using Modules.SampleShipments.Domain.OrderCache;
using ModularTemplate.Application.Caching;
using ModularTemplate.Application.EventBus;
using ModularTemplate.Domain;

namespace Modules.SampleShipments.Presentation.IntegrationEvents.SampleOrders;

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

        // The OrderPlacedIntegrationEvent does not carry shipping address details
        // (SampleOrders doesn't have that data at placement time).
        // Cache what's available; ship-to fields will be empty until updated.
        var cache = new OrderCache
        {
            RefOrderId = integrationEvent.OrderId,
            CustomerId = integrationEvent.CustomerId,
            Status = integrationEvent.Status,
            ShipToName = string.Empty,
            ShipToAddressLine1 = string.Empty,
            ShipToAddressLine2 = null,
            ShipToCity = string.Empty,
            ShipToState = string.Empty,
            ShipToPostalCode = string.Empty,
            ShipToCountry = string.Empty,
            OrderedAtUtc = integrationEvent.OrderedAtUtc,
            LastSyncedAtUtc = dateTimeProvider.UtcNow
        };

        await orderCacheWriter.UpsertAsync(cache, cancellationToken);
    }
}
