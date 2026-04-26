using Modules.SampleShipments.Domain.Shipments;

namespace Modules.SampleShipments.Application.Shipments.GetShipments;

public sealed record ShipmentSummaryResponse(
    Guid Id,
    Guid OrderId,
    string Carrier,
    string ServiceLevel,
    ShipmentStatus Status,
    string ShipToName,
    string ShipToCity,
    string ShipToState,
    string ShipToCountry,
    DateTime? EstimatedDeliveryDate,
    int PackageCount,
    DateTime CreatedAtUtc);
