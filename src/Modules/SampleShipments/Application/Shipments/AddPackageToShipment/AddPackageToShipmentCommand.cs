using ModularTemplate.Application.Messaging;

namespace Modules.SampleShipments.Application.Shipments.AddPackageToShipment;

public sealed record AddPackageToShipmentCommand(
    Guid ShipmentId,
    string TrackingNumber,
    decimal WeightLbs,
    decimal LengthIn,
    decimal WidthIn,
    decimal HeightIn,
    decimal? DeclaredValueUsd) : ICommand;
