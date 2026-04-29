using Dapper;
using Microsoft.Extensions.DependencyInjection;
using Modules.SampleOrders.Domain;
using Modules.SampleOrders.Domain.Customers;
using Modules.SampleOrders.Domain.Orders;
using Modules.SampleOrders.Integration.Tests.ConsumerTests.Abstractions;
using Modules.SampleShipments.IntegrationEvents;
using ModularTemplate.Application.EventBus;
using ModularTemplate.Application.Persistence;
using ModularTemplate.Domain.ValueObjects;
using Npgsql;

namespace Modules.SampleOrders.Integration.Tests.ConsumerTests;

/// <summary>
/// Verifies that ShipmentDeliveredIntegrationEvent handler transitions the linked
/// order status to Delivered.
/// </summary>
public class ShipmentDeliveredConsumerTests(ConsumerTestFixture fixture)
    : ConsumerTestBase(fixture)
{
    [Fact]
    public async Task HandleAsync_ShipmentDelivered_SetsOrderStatusToDelivered()
    {
        // Arrange — seed a Shipped order (Shipped → Delivered is a valid transition)
        using var scope = Fixture.Services.CreateScope();
        var orderRepository = scope.ServiceProvider.GetRequiredService<IOrderRepository>();
        var customerRepository = scope.ServiceProvider.GetRequiredService<ICustomerRepository>();
        var unitOfWork = scope.ServiceProvider.GetRequiredService<IUnitOfWork<ISampleOrdersModule>>();

        var customerId = await CreateTestCustomerAsync(customerRepository, unitOfWork);
        var order = Order.Place(customerId, DateTime.UtcNow).Value;
        order.AddCustomLine(1, Money.Create(150m).Value);
        order.UpdateStatus(OrderStatus.Confirmed);
        order.UpdateStatus(OrderStatus.Shipped);
        orderRepository.Add(order);
        await unitOfWork.SaveChangesAsync();

        var evt = new ShipmentDeliveredIntegrationEvent(
            Id: Guid.CreateVersion7(),
            OccurredOnUtc: DateTime.UtcNow,
            ShipmentId: Guid.CreateVersion7(),
            OrderId: order.Id,
            DeliveredAtUtc: DateTime.UtcNow);

        var handler = scope.ServiceProvider
            .GetRequiredService<IIntegrationEventHandler<ShipmentDeliveredIntegrationEvent>>();

        // Act
        await handler.HandleAsync(evt);

        // Assert — order status updated to Delivered
        await using var conn = new NpgsqlConnection(Fixture.ResolvedConnectionString);
        var status = await conn.ExecuteScalarAsync<string>(
            "SELECT status FROM orders.orders WHERE id = @orderId",
            new { orderId = order.Id });

        Assert.Equal("Delivered", status);
    }

    [Fact]
    public async Task HandleAsync_ShipmentDelivered_WithUnknownOrderId_DoesNotThrow()
    {
        // Handler uses result pattern — unknown order should log warning, not throw
        using var scope = Fixture.Services.CreateScope();
        var handler = scope.ServiceProvider
            .GetRequiredService<IIntegrationEventHandler<ShipmentDeliveredIntegrationEvent>>();

        var evt = new ShipmentDeliveredIntegrationEvent(
            Id: Guid.CreateVersion7(),
            OccurredOnUtc: DateTime.UtcNow,
            ShipmentId: Guid.CreateVersion7(),
            OrderId: Guid.CreateVersion7(), // non-existent order
            DeliveredAtUtc: DateTime.UtcNow);

        // Act & Assert — should not throw
        var exception = await Record.ExceptionAsync(() => handler.HandleAsync(evt));
        Assert.Null(exception);
    }

    private static async Task<Guid> CreateTestCustomerAsync(
        ICustomerRepository customerRepository,
        IUnitOfWork<ISampleOrdersModule> unitOfWork)
    {
        var customer = Customer.Create("Deliver", null, "TestUser", null).Value;
        customerRepository.Add(customer);
        await unitOfWork.SaveChangesAsync();
        return customer.Id;
    }
}
