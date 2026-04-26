using ModularTemplate.Application.EventBus;

namespace Modules.SampleShipments.IntegrationEvents;

/// <summary>
/// Process Trigger event published when a shipment transitions to Delivered.
/// SampleOrders consumes this to mark the order as complete.
/// </summary>
[EventDetailType("mt.sampleShipments.shipmentDelivered")]
public sealed record ShipmentDeliveredIntegrationEvent(
    Guid Id,
    DateTime OccurredOnUtc,
    Guid ShipmentId,
    Guid OrderId,
    DateTime DeliveredAtUtc) : IntegrationEvent(Id, OccurredOnUtc);
