using ModularTemplate.Domain.Results;

namespace Modules.SampleShipments.Domain.Shipments;

public static class ShipmentErrors
{
    public static Error NotFound(Guid id) =>
        Error.NotFound("Shipments.NotFound", $"The shipment with Id '{id}' was not found.");

    public static readonly Error OrderNotFound =
        Error.NotFound("Shipments.OrderNotFound", "The order was not found in the local cache.");

    public static readonly Error OrderAlreadyHasActiveShipment =
        Error.Conflict("Shipments.OrderAlreadyHasActiveShipment", "A non-cancelled shipment already exists for this order.");

    public static readonly Error InvalidStatusTransition =
        Error.Conflict("Shipments.InvalidStatusTransition", "The requested status transition is not permitted from the current status.");

    public static readonly Error CannotCancelInTransit =
        Error.Conflict("Shipments.CannotCancelInTransit", "The shipment cannot be cancelled once it has reached InTransit or beyond.");

    public static readonly Error AlreadyCancelled =
        Error.Conflict("Shipments.AlreadyCancelled", "The shipment is already cancelled.");

    public static readonly Error TerminalState =
        Error.Conflict("Shipments.TerminalState", "No further transitions are permitted from a terminal state.");

    public static readonly Error PackagesLockedAfterInTransit =
        Error.Conflict("Shipments.PackagesLockedAfterInTransit", "Packages cannot be added once the shipment is InTransit or beyond.");

    public static readonly Error MissingTrackingNumbers =
        Error.Conflict("Shipments.MissingTrackingNumbers", "All packages must have a tracking number before moving to ReadyForPickup.");

    public static readonly Error NoPackages =
        Error.Conflict("Shipments.NoPackages", "A shipment must have at least one package before moving to ReadyForPickup.");
}
