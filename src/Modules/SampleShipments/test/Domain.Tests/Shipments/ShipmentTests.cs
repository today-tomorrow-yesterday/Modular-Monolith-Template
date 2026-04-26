using Modules.SampleShipments.Domain.Shipments;
using Modules.SampleShipments.Domain.Shipments.Events;
using Xunit;

namespace Modules.SampleShipments.Domain.Tests.Shipments;

public sealed class ShipmentTests
{
    private static readonly Guid ValidOrderId = Guid.CreateVersion7();
    private static readonly DateTime TestTime = new DateTime(2026, 1, 15, 12, 0, 0, DateTimeKind.Utc);

    // ─── Create ────────────────────────────────────────────────────

    [Fact]
    public void Create_returns_success_with_valid_parameters()
    {
        var result = CreateValidShipment();

        Assert.True(result.IsSuccess);
        Assert.Equal(ValidOrderId, result.Value.RefOrderId);
        Assert.Equal(ShipmentStatus.Created, result.Value.Status);
    }

    [Fact]
    public void Create_assigns_Id_and_raises_ShipmentCreatedDomainEvent()
    {
        var result = CreateValidShipment();

        Assert.True(result.IsSuccess);
        Assert.NotEqual(Guid.Empty, result.Value.Id);
        Assert.Contains(result.Value.DomainEvents, e => e is ShipmentCreatedDomainEvent);
    }

    [Fact]
    public void Create_returns_failure_when_carrier_is_empty()
    {
        var result = Shipment.Create(
            ValidOrderId, "", "Ground", "John Doe",
            "123 Main St", null, "Springfield", "IL", "62701", "US", null);

        Assert.True(result.IsFailure);
    }

    [Fact]
    public void Create_returns_failure_when_service_level_is_empty()
    {
        var result = Shipment.Create(
            ValidOrderId, "UPS", "", "John Doe",
            "123 Main St", null, "Springfield", "IL", "62701", "US", null);

        Assert.True(result.IsFailure);
    }

    // ─── AddPackage ────────────────────────────────────────────────

    [Fact]
    public void AddPackage_adds_package_to_created_shipment()
    {
        var shipment = CreateValidShipment().Value;

        var result = shipment.AddPackage("1Z999AA1", 5.0m, 10m, 8m, 6m, null);

        Assert.True(result.IsSuccess);
        Assert.Single(shipment.Packages);
    }

    [Fact]
    public void AddPackage_returns_failure_when_shipment_is_cancelled()
    {
        var shipment = CreateValidShipment().Value;
        shipment.AddPackage("1Z999AA1", 5m, 10m, 8m, 6m, null);
        shipment.Cancel(TestTime);

        var result = shipment.AddPackage("1Z999AA2", 3m, 8m, 6m, 4m, null);

        Assert.True(result.IsFailure);
        Assert.Equal(ShipmentErrors.AlreadyCancelled, result.Error);
    }

    [Fact]
    public void AddPackage_returns_failure_when_status_is_InTransit()
    {
        var shipment = CreateReadyForPickupShipment();
        shipment.TransitionTo(ShipmentStatus.InTransit, null, TestTime);

        var result = shipment.AddPackage("1Z999AA2", 3m, 8m, 6m, 4m, null);

        Assert.True(result.IsFailure);
        Assert.Equal(ShipmentErrors.PackagesLockedAfterInTransit, result.Error);
    }

    // ─── TransitionTo ──────────────────────────────────────────────

    [Fact]
    public void TransitionTo_Created_to_ReadyForPickup_succeeds_with_packages()
    {
        var shipment = CreateValidShipment().Value;
        shipment.AddPackage("1Z999AA1", 5m, 10m, 8m, 6m, null);
        shipment.ClearDomainEvents();

        var result = shipment.TransitionTo(ShipmentStatus.ReadyForPickup, null, TestTime);

        Assert.True(result.IsSuccess);
        Assert.Equal(ShipmentStatus.ReadyForPickup, shipment.Status);
        Assert.Contains(shipment.DomainEvents, e => e is ShipmentStatusChangedDomainEvent c && c.NewStatus == ShipmentStatus.ReadyForPickup);
    }

    [Fact]
    public void TransitionTo_Created_to_ReadyForPickup_fails_without_packages()
    {
        var shipment = CreateValidShipment().Value;

        var result = shipment.TransitionTo(ShipmentStatus.ReadyForPickup, null, TestTime);

        Assert.True(result.IsFailure);
        Assert.Equal(ShipmentErrors.NoPackages, result.Error);
    }

    [Fact]
    public void TransitionTo_ReadyForPickup_to_InTransit_succeeds()
    {
        var shipment = CreateReadyForPickupShipment();
        shipment.ClearDomainEvents();

        var result = shipment.TransitionTo(ShipmentStatus.InTransit, "Carrier picked up", TestTime);

        Assert.True(result.IsSuccess);
        Assert.Equal(ShipmentStatus.InTransit, shipment.Status);
        Assert.Contains(shipment.DomainEvents, e => e is ShipmentStatusChangedDomainEvent c && c.NewStatus == ShipmentStatus.InTransit);
    }

    [Fact]
    public void TransitionTo_InTransit_to_Delivered_succeeds_via_OutForDelivery()
    {
        var shipment = CreateReadyForPickupShipment();
        shipment.TransitionTo(ShipmentStatus.InTransit, null, TestTime);
        shipment.TransitionTo(ShipmentStatus.OutForDelivery, null, TestTime);

        var result = shipment.TransitionTo(ShipmentStatus.Delivered, "Delivered", TestTime);

        Assert.True(result.IsSuccess);
        Assert.Equal(ShipmentStatus.Delivered, shipment.Status);
    }

    [Fact]
    public void TransitionTo_rejects_invalid_transition()
    {
        var shipment = CreateValidShipment().Value;

        var result = shipment.TransitionTo(ShipmentStatus.Delivered, null, TestTime);

        Assert.True(result.IsFailure);
        Assert.Equal(ShipmentErrors.InvalidStatusTransition, result.Error);
    }

    [Fact]
    public void TransitionTo_rejects_transition_from_terminal_state_Delivered()
    {
        var shipment = CreateReadyForPickupShipment();
        shipment.TransitionTo(ShipmentStatus.InTransit, null, TestTime);
        shipment.TransitionTo(ShipmentStatus.OutForDelivery, null, TestTime);
        shipment.TransitionTo(ShipmentStatus.Delivered, null, TestTime);

        var result = shipment.TransitionTo(ShipmentStatus.Failed, null, TestTime);

        Assert.True(result.IsFailure);
        Assert.Equal(ShipmentErrors.TerminalState, result.Error);
    }

    [Fact]
    public void TransitionTo_AttemptedDelivery_can_go_to_OutForDelivery()
    {
        var shipment = CreateReadyForPickupShipment();
        shipment.TransitionTo(ShipmentStatus.InTransit, null, TestTime);
        shipment.TransitionTo(ShipmentStatus.AttemptedDelivery, null, TestTime);

        var result = shipment.TransitionTo(ShipmentStatus.OutForDelivery, null, TestTime);

        Assert.True(result.IsSuccess);
        Assert.Equal(ShipmentStatus.OutForDelivery, shipment.Status);
    }

    [Fact]
    public void TransitionTo_adds_tracking_event_when_description_provided()
    {
        var shipment = CreateReadyForPickupShipment();

        shipment.TransitionTo(ShipmentStatus.InTransit, "Picked up by carrier", TestTime);

        var package = shipment.Packages.First();
        Assert.Single(package.TrackingEvents);
        Assert.Equal("Picked up by carrier", package.TrackingEvents.First().Description);
    }

    // ─── Cancel ────────────────────────────────────────────────────

    [Fact]
    public void Cancel_succeeds_from_Created()
    {
        var shipment = CreateValidShipment().Value;
        shipment.ClearDomainEvents();

        var result = shipment.Cancel(TestTime);

        Assert.True(result.IsSuccess);
        Assert.Equal(ShipmentStatus.Cancelled, shipment.Status);
        Assert.Equal(TestTime, shipment.CancelledAtUtc);
        Assert.Contains(shipment.DomainEvents, e => e is ShipmentCancelledDomainEvent);
    }

    [Fact]
    public void Cancel_succeeds_from_ReadyForPickup()
    {
        var shipment = CreateReadyForPickupShipment();

        var result = shipment.Cancel(TestTime);

        Assert.True(result.IsSuccess);
        Assert.Equal(ShipmentStatus.Cancelled, shipment.Status);
    }

    [Fact]
    public void Cancel_returns_failure_when_InTransit()
    {
        var shipment = CreateReadyForPickupShipment();
        shipment.TransitionTo(ShipmentStatus.InTransit, null, TestTime);

        var result = shipment.Cancel(TestTime);

        Assert.True(result.IsFailure);
        Assert.Equal(ShipmentErrors.CannotCancelInTransit, result.Error);
    }

    [Fact]
    public void Cancel_returns_failure_when_already_cancelled()
    {
        var shipment = CreateValidShipment().Value;
        shipment.Cancel(TestTime);

        var result = shipment.Cancel(TestTime);

        Assert.True(result.IsFailure);
        Assert.Equal(ShipmentErrors.AlreadyCancelled, result.Error);
    }

    // ─── Helpers ───────────────────────────────────────────────────

    private static ModularTemplate.Domain.Results.Result<Shipment> CreateValidShipment()
    {
        return Shipment.Create(
            ValidOrderId, "UPS", "Ground", "John Doe",
            "123 Main St", null, "Springfield", "IL", "62701", "US", null);
    }

    private static Shipment CreateReadyForPickupShipment()
    {
        var shipment = CreateValidShipment().Value;
        shipment.AddPackage("1Z999AA1", 5m, 10m, 8m, 6m, null);
        shipment.TransitionTo(ShipmentStatus.ReadyForPickup, null, TestTime);
        return shipment;
    }
}
