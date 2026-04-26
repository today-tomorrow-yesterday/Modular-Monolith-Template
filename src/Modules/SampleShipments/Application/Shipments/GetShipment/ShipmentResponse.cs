using Modules.SampleShipments.Domain.Shipments;

namespace Modules.SampleShipments.Application.Shipments.GetShipment;

public sealed record ShipmentResponse(
    Guid Id,
    Guid OrderId,
    string Carrier,
    string ServiceLevel,
    ShipmentStatus Status,
    string ShipToName,
    string ShipToAddressLine1,
    string? ShipToAddressLine2,
    string ShipToCity,
    string ShipToState,
    string ShipToPostalCode,
    string ShipToCountry,
    DateTime? EstimatedDeliveryDate,
    DateTime? CancelledAtUtc,
    IReadOnlyCollection<ShipmentPackageResponse> Packages,
    DateTime CreatedAtUtc,
    Guid CreatedByUserId,
    DateTime? ModifiedAtUtc,
    Guid? ModifiedByUserId);

public sealed record ShipmentPackageResponse(
    Guid Id,
    string TrackingNumber,
    decimal WeightLbs,
    decimal LengthIn,
    decimal WidthIn,
    decimal HeightIn,
    decimal? DeclaredValueUsd,
    IReadOnlyCollection<TrackingEventResponse> TrackingEvents);

public sealed record TrackingEventResponse(
    Guid Id,
    ShipmentStatus Status,
    string Description,
    string? LocationCity,
    string? LocationState,
    string? LocationCountry,
    DateTime OccurredAtUtc);
