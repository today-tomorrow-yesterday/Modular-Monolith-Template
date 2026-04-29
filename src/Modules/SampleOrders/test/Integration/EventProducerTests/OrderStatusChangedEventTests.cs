using MediatR;
using Microsoft.Extensions.DependencyInjection;
using Modules.SampleOrders.Application.Orders.UpdateOrderStatus;
using Modules.SampleOrders.Domain;
using Modules.SampleOrders.Domain.Orders;
using Modules.SampleOrders.Integration.Tests.EventProducerTests.Abstractions;
using Modules.SampleOrders.IntegrationEvents;
using ModularTemplate.Application.Persistence;
using ModularTemplate.Domain.ValueObjects;

namespace Modules.SampleOrders.Integration.Tests.EventProducerTests;

/// <summary>
/// Verifies that transitioning an order status causes OrderStatusChangedIntegrationEvent
/// to be published via the outbox pipeline.
/// </summary>
public class OrderStatusChangedEventTests(EventProducerTestFixture fixture)
    : EventProducerTestBase(fixture)
{
    [Fact]
    public async Task ConfirmOrder_Publishes_OrderStatusChangedIntegrationEvent()
    {
        // Arrange — create a Pending order
        using var scope = Fixture.Services.CreateScope();
        var orderRepository = scope.ServiceProvider.GetRequiredService<IOrderRepository>();
        var unitOfWork = scope.ServiceProvider.GetRequiredService<IUnitOfWork<ISampleOrdersModule>>();
        var sender = scope.ServiceProvider.GetRequiredService<ISender>();

        var order = Order.Place(Fixture.TestCustomerId, DateTime.UtcNow).Value;
        order.AddCustomLine(1, Money.Create(75m).Value);
        orderRepository.Add(order);
        await unitOfWork.SaveChangesAsync();

        // Flush and clear the OrderPlaced event from outbox so spy is clean
        await Fixture.FlushOutboxAsync();
        Fixture.Spy.Clear();

        // Act — confirm the order (Pending → Confirmed)
        var result = await sender.Send(new UpdateOrderStatusCommand(order.Id, OrderStatus.Confirmed));
        Assert.True(result.IsSuccess, $"Confirm failed: {result.Error}");

        await Fixture.FlushOutboxAsync();

        // Assert
        Assert.True(Fixture.Spy.HasEvent<OrderStatusChangedIntegrationEvent>(),
            "Expected OrderStatusChangedIntegrationEvent to be published");

        var evt = Fixture.Spy.GetSingle<OrderStatusChangedIntegrationEvent>();
        Assert.Equal(order.Id, evt.OrderId);
        Assert.Equal("Confirmed", evt.NewStatus);
        Assert.NotEqual(Guid.Empty, evt.Id);
    }

    [Fact]
    public async Task ConfirmOrder_Does_Not_Publish_OrderPlacedIntegrationEvent()
    {
        // Arrange — create a Pending order and flush its creation event
        using var scope = Fixture.Services.CreateScope();
        var orderRepository = scope.ServiceProvider.GetRequiredService<IOrderRepository>();
        var unitOfWork = scope.ServiceProvider.GetRequiredService<IUnitOfWork<ISampleOrdersModule>>();
        var sender = scope.ServiceProvider.GetRequiredService<ISender>();

        var order = Order.Place(Fixture.TestCustomerId, DateTime.UtcNow).Value;
        order.AddCustomLine(1, Money.Create(25m).Value);
        orderRepository.Add(order);
        await unitOfWork.SaveChangesAsync();

        await Fixture.FlushOutboxAsync();
        Fixture.Spy.Clear();

        // Act
        await sender.Send(new UpdateOrderStatusCommand(order.Id, OrderStatus.Confirmed));
        await Fixture.FlushOutboxAsync();

        // Assert — status change raises StatusChanged, NOT another OrderPlaced
        Assert.True(Fixture.Spy.HasEvent<OrderStatusChangedIntegrationEvent>());
        Assert.False(Fixture.Spy.HasEvent<OrderPlacedIntegrationEvent>());
    }

    [Fact]
    public async Task ShipOrder_Publishes_OrderStatusChangedIntegrationEvent_WithShippedStatus()
    {
        // Arrange — create and confirm order
        using var scope = Fixture.Services.CreateScope();
        var orderRepository = scope.ServiceProvider.GetRequiredService<IOrderRepository>();
        var unitOfWork = scope.ServiceProvider.GetRequiredService<IUnitOfWork<ISampleOrdersModule>>();
        var sender = scope.ServiceProvider.GetRequiredService<ISender>();

        var order = Order.Place(Fixture.TestCustomerId, DateTime.UtcNow).Value;
        order.AddCustomLine(3, Money.Create(10m).Value);
        orderRepository.Add(order);
        await unitOfWork.SaveChangesAsync();

        await sender.Send(new UpdateOrderStatusCommand(order.Id, OrderStatus.Confirmed));
        await Fixture.FlushOutboxAsync();
        Fixture.Spy.Clear();

        // Act — ship the order (Confirmed → Shipped)
        var result = await sender.Send(new UpdateOrderStatusCommand(order.Id, OrderStatus.Shipped));
        Assert.True(result.IsSuccess, $"Ship failed: {result.Error}");

        await Fixture.FlushOutboxAsync();

        // Assert
        var evt = Fixture.Spy.GetSingle<OrderStatusChangedIntegrationEvent>();
        Assert.Equal(order.Id, evt.OrderId);
        Assert.Equal("Shipped", evt.NewStatus);
    }
}
