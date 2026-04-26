namespace Modules.SampleShipments.Domain.Shipments;

public enum ShipmentStatus
{
    Created,
    ReadyForPickup,
    InTransit,
    OutForDelivery,
    Delivered,
    AttemptedDelivery,
    Failed,
    Cancelled
}
