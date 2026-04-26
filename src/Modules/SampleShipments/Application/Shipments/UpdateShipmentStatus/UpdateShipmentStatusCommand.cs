using Modules.SampleShipments.Domain.Shipments;
using ModularTemplate.Application.Messaging;

namespace Modules.SampleShipments.Application.Shipments.UpdateShipmentStatus;

public sealed record UpdateShipmentStatusCommand(
    Guid Id,
    ShipmentStatus NewStatus,
    string? TrackingDescription,
    DateTime? OccurredAtUtc,
    DateTime? EstimatedDeliveryDate) : ICommand;
