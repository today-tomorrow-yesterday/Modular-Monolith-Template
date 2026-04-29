using Modules.SampleOrders.Domain.Orders;
using Modules.SampleOrders.Domain.Orders.Events;
using Modules.SampleOrders.Domain.ValueObjects;
using ModularTemplate.Domain.ValueObjects;
using Xunit;

namespace Modules.SampleOrders.Domain.Tests.Orders;

public sealed class OrderTests
{
    private static readonly Guid ValidCustomerId = Guid.CreateVersion7();

    // ─── Place ────────────────────────────────────────────────────

    [Fact]
    public void Place_returns_success_with_valid_customerId()
    {
        // Arrange & Act
        var result = Order.Place(ValidCustomerId, DateTime.UtcNow);

        // Assert
        Assert.True(result.IsSuccess);
        Assert.Equal(ValidCustomerId, result.Value.CustomerId);
        Assert.Equal(OrderStatus.Pending, result.Value.Status);
    }

    [Fact]
    public void Place_returns_failure_when_customerId_is_empty()
    {
        // Arrange & Act
        var result = Order.Place(Guid.Empty, DateTime.UtcNow);

        // Assert
        Assert.True(result.IsFailure);
        Assert.Equal(OrderErrors.CustomerRequired, result.Error);
    }

    [Fact]
    public void Place_assigns_Id_and_raises_OrderPlacedDomainEvent()
    {
        // Arrange & Act
        var result = Order.Place(ValidCustomerId, DateTime.UtcNow);

        // Assert
        Assert.True(result.IsSuccess);
        Assert.NotEqual(Guid.Empty, result.Value.Id);
        Assert.Contains(
            result.Value.DomainEvents,
            e => e is OrderPlacedDomainEvent);
    }

    // ─── AddProductLine ──────────────────────────────────────────

    [Fact]
    public void AddProductLine_adds_line_and_raises_event()
    {
        // Arrange
        var order = Order.Place(ValidCustomerId, DateTime.UtcNow).Value;
        order.ClearDomainEvents();
        var unitPrice = Money.Create(10.00m).Value;

        // Act
        var result = order.AddProductLine(2, unitPrice, productCacheId: 5);

        // Assert
        Assert.True(result.IsSuccess);
        Assert.Single(order.Lines);
        Assert.Contains(
            order.DomainEvents,
            e => e is OrderLineAddedDomainEvent);
    }

    [Fact]
    public void AddProductLine_returns_failure_when_not_pending()
    {
        // Arrange
        var order = Order.Place(ValidCustomerId, DateTime.UtcNow).Value;
        order.UpdateStatus(OrderStatus.Confirmed);
        var unitPrice = Money.Create(10.00m).Value;

        // Act
        var result = order.AddProductLine(1, unitPrice);

        // Assert
        Assert.True(result.IsFailure);
        Assert.Equal(OrderErrors.CannotModifyNonPendingOrder, result.Error);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(-1)]
    public void AddProductLine_returns_failure_when_quantity_invalid(int quantity)
    {
        // Arrange
        var order = Order.Place(ValidCustomerId, DateTime.UtcNow).Value;
        var unitPrice = Money.Create(10.00m).Value;

        // Act
        var result = order.AddProductLine(quantity, unitPrice);

        // Assert
        Assert.True(result.IsFailure);
        Assert.Equal(OrderErrors.QuantityInvalid, result.Error);
    }

    // ─── AddCustomLine ───────────────────────────────────────────

    [Fact]
    public void AddCustomLine_adds_line_and_raises_event()
    {
        // Arrange
        var order = Order.Place(ValidCustomerId, DateTime.UtcNow).Value;
        order.ClearDomainEvents();
        var unitPrice = Money.Create(25.00m).Value;

        // Act
        var result = order.AddCustomLine(3, unitPrice);

        // Assert
        Assert.True(result.IsSuccess);
        Assert.Single(order.Lines);
        Assert.Contains(
            order.DomainEvents,
            e => e is OrderLineAddedDomainEvent);
    }

    // ─── RemoveLine ──────────────────────────────────────────────

    [Fact]
    public void RemoveLine_removes_existing_line()
    {
        // Arrange
        var order = Order.Place(ValidCustomerId, DateTime.UtcNow).Value;
        var unitPrice = Money.Create(10.00m).Value;
        order.AddProductLine(1, unitPrice);
        var lineId = order.Lines.First().Id;
        order.ClearDomainEvents();

        // Act
        var result = order.RemoveLine(lineId);

        // Assert
        Assert.True(result.IsSuccess);
        Assert.Empty(order.Lines);
        Assert.Contains(
            order.DomainEvents,
            e => e is OrderLineRemovedDomainEvent);
    }

    [Fact]
    public void RemoveLine_returns_failure_when_line_not_found()
    {
        // Arrange
        var order = Order.Place(ValidCustomerId, DateTime.UtcNow).Value;

        // Act
        var result = order.RemoveLine(Guid.CreateVersion7());

        // Assert
        Assert.True(result.IsFailure);
        Assert.Equal(OrderErrors.LineNotFound, result.Error);
    }

    // ─── UpdateStatus ────────────────────────────────────────────

    [Fact]
    public void UpdateStatus_transitions_pending_to_confirmed()
    {
        // Arrange
        var order = Order.Place(ValidCustomerId, DateTime.UtcNow).Value;
        order.ClearDomainEvents();

        // Act
        var result = order.UpdateStatus(OrderStatus.Confirmed);

        // Assert
        Assert.True(result.IsSuccess);
        Assert.Equal(OrderStatus.Confirmed, order.Status);
        Assert.Contains(
            order.DomainEvents,
            e => e is OrderStatusChangedDomainEvent);
    }

    [Fact]
    public void UpdateStatus_rejects_invalid_transition()
    {
        // Arrange — Pending cannot go directly to Delivered
        var order = Order.Place(ValidCustomerId, DateTime.UtcNow).Value;

        // Act
        var result = order.UpdateStatus(OrderStatus.Delivered);

        // Assert
        Assert.True(result.IsFailure);
        Assert.Equal(OrderErrors.InvalidStatusTransition, result.Error);
    }

    [Fact]
    public void UpdateStatus_rejects_transition_from_delivered()
    {
        // Arrange — Delivered is a terminal state
        var order = Order.Place(ValidCustomerId, DateTime.UtcNow).Value;
        order.UpdateStatus(OrderStatus.Confirmed);
        order.UpdateStatus(OrderStatus.Shipped);
        order.UpdateStatus(OrderStatus.Delivered);

        // Act
        var result = order.UpdateStatus(OrderStatus.Cancelled);

        // Assert
        Assert.True(result.IsFailure);
        Assert.Equal(OrderErrors.InvalidStatusTransition, result.Error);
    }

    // ─── SetShippingAddress ──────────────────────────────────────

    [Fact]
    public void SetShippingAddress_on_order_creates_address()
    {
        // Arrange
        var order = Order.Place(ValidCustomerId, DateTime.UtcNow).Value;
        order.ClearDomainEvents();
        var address = Address.Create("123 Main St", null, "Springfield", "IL", "62701");

        // Act
        var result = order.SetShippingAddress(address);

        // Assert
        Assert.True(result.IsSuccess);
        Assert.NotNull(order.ShippingAddress);
        Assert.Equal("123 Main St", order.ShippingAddress.Address.AddressLine1);
        Assert.Equal("Springfield", order.ShippingAddress.Address.City);
    }

    [Fact]
    public void SetShippingAddress_on_order_with_existing_address_updates_it()
    {
        // Arrange
        var order = Order.Place(ValidCustomerId, DateTime.UtcNow).Value;
        var firstAddress = Address.Create("123 Main St", null, "Springfield", "IL", "62701");
        order.SetShippingAddress(firstAddress);
        order.ClearDomainEvents();
        var secondAddress = Address.Create("456 Oak Ave", "Apt 2", "Chicago", "IL", "60601");

        // Act
        var result = order.SetShippingAddress(secondAddress);

        // Assert
        Assert.True(result.IsSuccess);
        Assert.NotNull(order.ShippingAddress);
        Assert.Equal("456 Oak Ave", order.ShippingAddress.Address.AddressLine1);
        Assert.Equal("Chicago", order.ShippingAddress.Address.City);
    }

    [Fact]
    public void SetShippingAddress_raises_ShippingAddressCreatedDomainEvent()
    {
        // Arrange
        var order = Order.Place(ValidCustomerId, DateTime.UtcNow).Value;
        order.ClearDomainEvents();
        var address = Address.Create("123 Main St", null, "Springfield", "IL", "62701");

        // Act
        order.SetShippingAddress(address);

        // Assert
        Assert.Contains(
            order.DomainEvents,
            e => e is ShippingAddressCreatedDomainEvent);
    }

    [Fact]
    public void SetShippingAddress_raises_ShippingAddressChangedDomainEvent()
    {
        // Arrange
        var order = Order.Place(ValidCustomerId, DateTime.UtcNow).Value;
        var firstAddress = Address.Create("123 Main St", null, "Springfield", "IL", "62701");
        order.SetShippingAddress(firstAddress);
        order.ClearDomainEvents();
        var secondAddress = Address.Create("456 Oak Ave", null, "Chicago", "IL", "60601");

        // Act
        order.SetShippingAddress(secondAddress);

        // Assert
        Assert.Contains(
            order.DomainEvents,
            e => e is ShippingAddressChangedDomainEvent);
        Assert.DoesNotContain(
            order.DomainEvents,
            e => e is ShippingAddressCreatedDomainEvent);
    }
}
