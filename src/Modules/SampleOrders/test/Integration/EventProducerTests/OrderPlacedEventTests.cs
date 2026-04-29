using Microsoft.Extensions.DependencyInjection;
using Modules.SampleOrders.Domain;
using Modules.SampleOrders.Domain.Orders;
using Modules.SampleOrders.Integration.Tests.EventProducerTests.Abstractions;
using Modules.SampleOrders.IntegrationEvents;
using ModularTemplate.Application.Persistence;
using ModularTemplate.Domain.ValueObjects;

namespace Modules.SampleOrders.Integration.Tests.EventProducerTests;

/// <summary>
/// Verifies that placing an order causes OrderPlacedIntegrationEvent
/// to be published via the outbox pipeline.
/// </summary>
public class OrderPlacedEventTests(EventProducerTestFixture fixture)
    : EventProducerTestBase(fixture)
{
    [Fact]
    public async Task PlaceOrder_Publishes_OrderPlacedIntegrationEvent()
    {
        // Arrange — create order directly via domain to bypass PlaceOrderCommand complexity
        using var scope = Fixture.Services.CreateScope();
        var orderRepository = scope.ServiceProvider.GetRequiredService<IOrderRepository>();
        var unitOfWork = scope.ServiceProvider.GetRequiredService<IUnitOfWork<ISampleOrdersModule>>();

        var orderResult = Order.Place(Fixture.TestCustomerId, DateTime.UtcNow);
        Assert.True(orderResult.IsSuccess, $"Order.Place failed: {orderResult.Error}");

        var order = orderResult.Value;
        var money = Money.Create(99.99m).Value;
        order.AddCustomLine(2, money, new CustomLineDetails { Description = "Test item" });

        orderRepository.Add(order);
        await unitOfWork.SaveChangesAsync();

        // Act — flush outbox to trigger domain event handler → publish integration event
        await Fixture.FlushOutboxAsync();

        // Assert
        Assert.True(Fixture.Spy.HasEvent<OrderPlacedIntegrationEvent>(),
            "Expected OrderPlacedIntegrationEvent to be published");

        var evt = Fixture.Spy.GetSingle<OrderPlacedIntegrationEvent>();
        Assert.Equal(order.Id, evt.OrderId);
        Assert.Equal(Fixture.TestCustomerId, evt.CustomerId);
        Assert.Equal("Pending", evt.Status);
        Assert.NotEmpty(evt.Lines);
        Assert.Equal(199.98m, evt.TotalPrice);
        Assert.Equal("USD", evt.Currency);
        Assert.NotEqual(Guid.Empty, evt.Id);
    }

    [Fact]
    public async Task PlaceOrder_Does_Not_Publish_OrderStatusChangedIntegrationEvent()
    {
        // Arrange
        using var scope = Fixture.Services.CreateScope();
        var orderRepository = scope.ServiceProvider.GetRequiredService<IOrderRepository>();
        var unitOfWork = scope.ServiceProvider.GetRequiredService<IUnitOfWork<ISampleOrdersModule>>();

        var order = Order.Place(Fixture.TestCustomerId, DateTime.UtcNow).Value;
        order.AddCustomLine(1, Money.Create(50m).Value);

        orderRepository.Add(order);
        await unitOfWork.SaveChangesAsync();

        // Act
        await Fixture.FlushOutboxAsync();

        // Assert — placing an order raises OrderPlaced, NOT OrderStatusChanged
        Assert.True(Fixture.Spy.HasEvent<OrderPlacedIntegrationEvent>());
        Assert.False(Fixture.Spy.HasEvent<OrderStatusChangedIntegrationEvent>());
    }
}
