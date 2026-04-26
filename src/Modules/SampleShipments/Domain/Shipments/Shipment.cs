using Modules.SampleShipments.Domain.Shipments.Events;
using ModularTemplate.Domain.Auditing;
using ModularTemplate.Domain.Entities;
using ModularTemplate.Domain.Results;

namespace Modules.SampleShipments.Domain.Shipments;

public sealed class Shipment : SoftDeletableEntity, IAggregateRoot
{
    private readonly List<ShipmentPackage> _packages = [];

    private Shipment() { }

    public Guid RefOrderId { get; private set; }

    [SensitiveData]
    public string ShipToName { get; private set; } = string.Empty;

    [SensitiveData]
    public string ShipToAddressLine1 { get; private set; } = string.Empty;

    [SensitiveData]
    public string? ShipToAddressLine2 { get; private set; }

    [SensitiveData]
    public string ShipToCity { get; private set; } = string.Empty;

    [SensitiveData]
    public string ShipToState { get; private set; } = string.Empty;

    [SensitiveData]
    public string ShipToPostalCode { get; private set; } = string.Empty;

    public string ShipToCountry { get; private set; } = string.Empty;

    public string Carrier { get; private set; } = string.Empty;

    public string ServiceLevel { get; private set; } = string.Empty;

    public ShipmentStatus Status { get; private set; }

    public DateTime? EstimatedDeliveryDate { get; private set; }

    public DateTime? CancelledAtUtc { get; private set; }

    public IReadOnlyCollection<ShipmentPackage> Packages => _packages.AsReadOnly();

    // ─── Factory Methods ───────────────────────────────────────────

    public static Result<Shipment> Create(
        Guid refOrderId,
        string carrier,
        string serviceLevel,
        string shipToName,
        string shipToAddressLine1,
        string? shipToAddressLine2,
        string shipToCity,
        string shipToState,
        string shipToPostalCode,
        string shipToCountry,
        DateTime? estimatedDeliveryDate)
    {
        if (refOrderId == Guid.Empty)
        {
            return Result.Failure<Shipment>(ShipmentErrors.OrderNotFound);
        }

        if (string.IsNullOrWhiteSpace(carrier))
        {
            return Result.Failure<Shipment>(Error.Validation("Shipments.CarrierRequired", "Carrier is required."));
        }

        if (string.IsNullOrWhiteSpace(serviceLevel))
        {
            return Result.Failure<Shipment>(Error.Validation("Shipments.ServiceLevelRequired", "Service level is required."));
        }

        var shipment = new Shipment
        {
            RefOrderId = refOrderId,
            Carrier = carrier,
            ServiceLevel = serviceLevel,
            ShipToName = shipToName,
            ShipToAddressLine1 = shipToAddressLine1,
            ShipToAddressLine2 = shipToAddressLine2,
            ShipToCity = shipToCity,
            ShipToState = shipToState,
            ShipToPostalCode = shipToPostalCode,
            ShipToCountry = shipToCountry,
            EstimatedDeliveryDate = estimatedDeliveryDate,
            Status = ShipmentStatus.Created
        };

        shipment.Raise(new ShipmentCreatedDomainEvent());

        return shipment;
    }

    // ─── Package Management ────────────────────────────────────────

    public Result AddPackage(
        string trackingNumber,
        decimal weightLbs,
        decimal lengthIn,
        decimal widthIn,
        decimal heightIn,
        decimal? declaredValueUsd)
    {
        if (Status == ShipmentStatus.Cancelled)
        {
            return Result.Failure(ShipmentErrors.AlreadyCancelled);
        }

        if (IsLockedForPackageChanges())
        {
            return Result.Failure(ShipmentErrors.PackagesLockedAfterInTransit);
        }

        var package = ShipmentPackage.Create(
            Id,
            trackingNumber,
            weightLbs,
            lengthIn,
            widthIn,
            heightIn,
            declaredValueUsd);

        _packages.Add(package);

        return Result.Success();
    }

    // ─── Status Transitions ────────────────────────────────────────

    public Result TransitionTo(ShipmentStatus newStatus, string? trackingDescription, DateTime occurredAtUtc)
    {
        if (IsTerminalState(Status))
        {
            return Result.Failure(ShipmentErrors.TerminalState);
        }

        if (!IsValidTransition(Status, newStatus))
        {
            return Result.Failure(ShipmentErrors.InvalidStatusTransition);
        }

        // Validate packages have tracking numbers when moving to ReadyForPickup
        if (newStatus == ShipmentStatus.ReadyForPickup)
        {
            if (_packages.Count == 0)
            {
                return Result.Failure(ShipmentErrors.NoPackages);
            }

            if (_packages.Any(p => string.IsNullOrWhiteSpace(p.TrackingNumber)))
            {
                return Result.Failure(ShipmentErrors.MissingTrackingNumbers);
            }
        }

        Status = newStatus;

        // If a tracking description is provided, add tracking events to all packages
        if (!string.IsNullOrWhiteSpace(trackingDescription))
        {
            foreach (var package in _packages)
            {
                package.AddTrackingEvent(newStatus, trackingDescription, null, null, null, occurredAtUtc);
            }
        }

        Raise(new ShipmentStatusChangedDomainEvent(newStatus));

        return Result.Success();
    }

    public Result TransitionToWithEstimatedDelivery(
        ShipmentStatus newStatus,
        string? trackingDescription,
        DateTime? estimatedDeliveryDate,
        DateTime occurredAtUtc)
    {
        var result = TransitionTo(newStatus, trackingDescription, occurredAtUtc);

        if (result.IsFailure)
        {
            return result;
        }

        if (estimatedDeliveryDate.HasValue)
        {
            EstimatedDeliveryDate = estimatedDeliveryDate;
        }

        return Result.Success();
    }

    public Result Cancel(DateTime cancelledAtUtc)
    {
        if (Status == ShipmentStatus.Cancelled)
        {
            return Result.Failure(ShipmentErrors.AlreadyCancelled);
        }

        if (!CanCancel(Status))
        {
            return Result.Failure(ShipmentErrors.CannotCancelInTransit);
        }

        Status = ShipmentStatus.Cancelled;
        CancelledAtUtc = cancelledAtUtc;

        Raise(new ShipmentCancelledDomainEvent());

        return Result.Success();
    }

    // ─── Private Helpers ───────────────────────────────────────────

    private static bool IsTerminalState(ShipmentStatus status)
    {
        return status is ShipmentStatus.Delivered
            or ShipmentStatus.Failed
            or ShipmentStatus.Cancelled;
    }

    private static bool CanCancel(ShipmentStatus status)
    {
        return status is ShipmentStatus.Created or ShipmentStatus.ReadyForPickup;
    }

    private bool IsLockedForPackageChanges()
    {
        return Status is ShipmentStatus.InTransit
            or ShipmentStatus.OutForDelivery
            or ShipmentStatus.Delivered
            or ShipmentStatus.AttemptedDelivery
            or ShipmentStatus.Failed;
    }

    private static bool IsValidTransition(ShipmentStatus from, ShipmentStatus to)
    {
        return (from, to) switch
        {
            (ShipmentStatus.Created, ShipmentStatus.ReadyForPickup) => true,
            (ShipmentStatus.ReadyForPickup, ShipmentStatus.InTransit) => true,
            (ShipmentStatus.InTransit, ShipmentStatus.OutForDelivery) => true,
            (ShipmentStatus.InTransit, ShipmentStatus.AttemptedDelivery) => true,
            (ShipmentStatus.InTransit, ShipmentStatus.Failed) => true,
            (ShipmentStatus.OutForDelivery, ShipmentStatus.Delivered) => true,
            (ShipmentStatus.OutForDelivery, ShipmentStatus.AttemptedDelivery) => true,
            (ShipmentStatus.OutForDelivery, ShipmentStatus.Failed) => true,
            (ShipmentStatus.AttemptedDelivery, ShipmentStatus.OutForDelivery) => true,
            (ShipmentStatus.AttemptedDelivery, ShipmentStatus.Failed) => true,
            _ => false
        };
    }
}
