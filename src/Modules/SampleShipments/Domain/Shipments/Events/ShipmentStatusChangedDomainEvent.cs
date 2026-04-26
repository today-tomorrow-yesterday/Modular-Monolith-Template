using ModularTemplate.Domain.Events;

namespace Modules.SampleShipments.Domain.Shipments.Events;

public sealed record ShipmentStatusChangedDomainEvent(ShipmentStatus NewStatus) : DomainEvent;
