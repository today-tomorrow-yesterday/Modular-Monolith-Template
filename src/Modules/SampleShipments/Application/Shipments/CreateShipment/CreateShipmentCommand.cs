using ModularTemplate.Application.Messaging;

namespace Modules.SampleShipments.Application.Shipments.CreateShipment;

public sealed record CreateShipmentCommand(
    Guid OrderId,
    string Carrier,
    string ServiceLevel,
    string ShipToName,
    string ShipToAddressLine1,
    string? ShipToAddressLine2,
    string ShipToCity,
    string ShipToState,
    string ShipToPostalCode,
    string ShipToCountry,
    DateTime? EstimatedDeliveryDate) : ICommand<Guid>;
