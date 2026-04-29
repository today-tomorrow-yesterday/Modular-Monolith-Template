using MediatR;
using Microsoft.Extensions.Logging;
using Modules.SampleOrders.Application.Orders.UpdateOrderStatus;
using Modules.SampleOrders.Domain.Orders;
using Modules.SampleShipments.IntegrationEvents;
using ModularTemplate.Application.EventBus;

namespace Modules.SampleOrders.Presentation.IntegrationEvents;

internal sealed class ShipmentDeliveredIntegrationEventHandler(
    ISender sender,
    ILogger<ShipmentDeliveredIntegrationEventHandler> logger)
    : IntegrationEventHandler<ShipmentDeliveredIntegrationEvent>
{
    public override async Task HandleAsync(
        ShipmentDeliveredIntegrationEvent integrationEvent,
        CancellationToken cancellationToken = default)
    {
        logger.LogInformation(
            "Processing ShipmentDelivered: ShipmentId={ShipmentId}, OrderId={OrderId}, DeliveredAt={DeliveredAtUtc}",
            integrationEvent.ShipmentId,
            integrationEvent.OrderId,
            integrationEvent.DeliveredAtUtc);

        var command = new UpdateOrderStatusCommand(integrationEvent.OrderId, OrderStatus.Delivered);
        var result = await sender.Send(command, cancellationToken);

        if (result.IsFailure)
        {
            logger.LogWarning(
                "Failed to update order status to Delivered for OrderId={OrderId}: {Error}",
                integrationEvent.OrderId,
                result.Error);
        }
    }
}
