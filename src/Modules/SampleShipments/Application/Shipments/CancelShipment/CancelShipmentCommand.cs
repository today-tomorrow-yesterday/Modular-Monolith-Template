using ModularTemplate.Application.Messaging;

namespace Modules.SampleShipments.Application.Shipments.CancelShipment;

public sealed record CancelShipmentCommand(
    Guid Id,
    DateTime? CancelledAtUtc) : ICommand;
