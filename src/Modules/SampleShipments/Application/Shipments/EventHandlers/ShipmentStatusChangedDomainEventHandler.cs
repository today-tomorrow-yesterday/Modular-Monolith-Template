using Modules.SampleShipments.Domain.Shipments;
using Modules.SampleShipments.Domain.Shipments.Events;
using Modules.SampleShipments.IntegrationEvents;
using ModularTemplate.Application.EventBus;
using ModularTemplate.Application.Messaging;
using ModularTemplate.Domain;

namespace Modules.SampleShipments.Application.Shipments.EventHandlers;

internal sealed class ShipmentStatusChangedDomainEventHandler(
    IShipmentRepository shipmentRepository,
    IEventBus eventBus,
    IDateTimeProvider dateTimeProvider)
    : DomainEventHandler<ShipmentStatusChangedDomainEvent>
{
    public override async Task Handle(
        ShipmentStatusChangedDomainEvent domainEvent,
        CancellationToken cancellationToken = default)
    {
        var shipment = await shipmentRepository.GetByIdAsync(domainEvent.EntityId, cancellationToken);

        if (shipment is null)
        {
            return;
        }

        if (domainEvent.NewStatus == ShipmentStatus.InTransit)
        {
            var trackingNumbers = shipment.Packages
                .Select(p => p.TrackingNumber)
                .ToList()
                .AsReadOnly();

            await eventBus.PublishAsync(
                new ShipmentDispatchedIntegrationEvent(
                    Guid.CreateVersion7(),
                    dateTimeProvider.UtcNow,
                    shipment.Id,
                    shipment.RefOrderId,
                    shipment.Carrier,
                    trackingNumbers,
                    shipment.EstimatedDeliveryDate,
                    dateTimeProvider.UtcNow),
                cancellationToken);
        }
        else if (domainEvent.NewStatus == ShipmentStatus.Delivered)
        {
            await eventBus.PublishAsync(
                new ShipmentDeliveredIntegrationEvent(
                    Guid.CreateVersion7(),
                    dateTimeProvider.UtcNow,
                    shipment.Id,
                    shipment.RefOrderId,
                    dateTimeProvider.UtcNow),
                cancellationToken);
        }
    }
}
