using ModularTemplate.Application.Messaging;

namespace Modules.SampleShipments.Application.Shipments.GetShipment;

public sealed record GetShipmentQuery(Guid Id) : IQuery<ShipmentResponse>;
