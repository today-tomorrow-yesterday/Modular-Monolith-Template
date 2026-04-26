using ModularTemplate.Application.EventBus;

namespace Modules.SampleShipments.IntegrationEvents;

/// <summary>
/// Process Trigger event published when a shipment transitions to InTransit.
/// SampleOrders consumes this to mark the order as in transit.
/// </summary>
[EventDetailType("mt.sampleShipments.shipmentDispatched")]
public sealed record ShipmentDispatchedIntegrationEvent(
    Guid Id,
    DateTime OccurredOnUtc,
    Guid ShipmentId,
    Guid OrderId,
    string Carrier,
    IReadOnlyCollection<string> TrackingNumbers,
    DateTime? EstimatedDeliveryDate,
    DateTime DispatchedAtUtc) : IntegrationEvent(Id, OccurredOnUtc);
