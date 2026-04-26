using Modules.SampleShipments.Domain.Shipments;
using ModularTemplate.Application.Messaging;

namespace Modules.SampleShipments.Application.Shipments.GetShipments;

public sealed record GetShipmentsQuery(
    Guid? OrderId,
    ShipmentStatus? Status) : IQuery<IReadOnlyCollection<ShipmentSummaryResponse>>;
