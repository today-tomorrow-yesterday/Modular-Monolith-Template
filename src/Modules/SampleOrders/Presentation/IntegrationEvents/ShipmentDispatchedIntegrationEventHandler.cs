using MediatR;
using Microsoft.Extensions.Logging;
using Modules.SampleOrders.Application.Orders.UpdateOrderStatus;
using Modules.SampleOrders.Domain.Orders;
using Modules.SampleShipments.IntegrationEvents;
using ModularTemplate.Application.EventBus;

namespace Modules.SampleOrders.Presentation.IntegrationEvents;

internal sealed class ShipmentDispatchedIntegrationEventHandler(
    ISender sender,
    ILogger<ShipmentDispatchedIntegrationEventHandler> logger)
    : IntegrationEventHandler<ShipmentDispatchedIntegrationEvent>
{
    public override async Task HandleAsync(
        ShipmentDispatchedIntegrationEvent integrationEvent,
        CancellationToken cancellationToken = default)
    {
        logger.LogInformation(
            "Processing ShipmentDispatched: ShipmentId={ShipmentId}, OrderId={OrderId}, Carrier={Carrier}",
            integrationEvent.ShipmentId,
            integrationEvent.OrderId,
            integrationEvent.Carrier);

        var command = new UpdateOrderStatusCommand(integrationEvent.OrderId, OrderStatus.Shipped);
        var result = await sender.Send(command, cancellationToken);

        if (result.IsFailure)
        {
            logger.LogWarning(
                "Failed to update order status to Shipped for OrderId={OrderId}: {Error}",
                integrationEvent.OrderId,
                result.Error);
        }
    }
}
