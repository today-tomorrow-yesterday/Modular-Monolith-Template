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
/// Verifies that ShipmentDispatchedIntegrationEvent handler transitions the linked
/// order status to Shipped.
/// </summary>
public class ShipmentDispatchedConsumerTests(ConsumerTestFixture fixture)
    : ConsumerTestBase(fixture)
{
    [Fact]
    public async Task HandleAsync_ShipmentDispatched_SetsOrderStatusToShipped()
    {
        // Arrange — seed a Confirmed order (Confirmed → Shipped is a valid transition)
        using var scope = Fixture.Services.CreateScope();
        var orderRepository = scope.ServiceProvider.GetRequiredService<IOrderRepository>();
        var customerRepository = scope.ServiceProvider.GetRequiredService<ICustomerRepository>();
        var unitOfWork = scope.ServiceProvider.GetRequiredService<IUnitOfWork<ISampleOrdersModule>>();

        var customerId = await CreateTestCustomerAsync(customerRepository, unitOfWork);
        var order = Order.Place(customerId, DateTime.UtcNow).Value;
        order.AddCustomLine(1, Money.Create(100m).Value);
        order.UpdateStatus(OrderStatus.Confirmed);
        orderRepository.Add(order);
        await unitOfWork.SaveChangesAsync();

        var evt = new ShipmentDispatchedIntegrationEvent(
            Id: Guid.CreateVersion7(),
            OccurredOnUtc: DateTime.UtcNow,
            ShipmentId: Guid.CreateVersion7(),
            OrderId: order.Id,
            Carrier: "FedEx",
            TrackingNumbers: ["1Z999AA10123456784"],
            EstimatedDeliveryDate: null,
            DispatchedAtUtc: DateTime.UtcNow);

        var handler = scope.ServiceProvider
            .GetRequiredService<IIntegrationEventHandler<ShipmentDispatchedIntegrationEvent>>();

        // Act
        await handler.HandleAsync(evt);

        // Assert — order status updated to Shipped
        await using var conn = new NpgsqlConnection(Fixture.ResolvedConnectionString);
        var status = await conn.ExecuteScalarAsync<string>(
            "SELECT status FROM orders.orders WHERE id = @orderId",
            new { orderId = order.Id });

        Assert.Equal("Shipped", status);
    }

    [Fact]
    public async Task HandleAsync_ShipmentDispatched_WithUnknownOrderId_DoesNotThrow()
    {
        // Handler uses result pattern — unknown order should log warning, not throw
        using var scope = Fixture.Services.CreateScope();
        var handler = scope.ServiceProvider
            .GetRequiredService<IIntegrationEventHandler<ShipmentDispatchedIntegrationEvent>>();

        var evt = new ShipmentDispatchedIntegrationEvent(
            Id: Guid.CreateVersion7(),
            OccurredOnUtc: DateTime.UtcNow,
            ShipmentId: Guid.CreateVersion7(),
            OrderId: Guid.CreateVersion7(), // non-existent order
            Carrier: "UPS",
            TrackingNumbers: ["UPSTRK0001"],
            EstimatedDeliveryDate: null,
            DispatchedAtUtc: DateTime.UtcNow);

        // Act & Assert — should not throw
        var exception = await Record.ExceptionAsync(() => handler.HandleAsync(evt));
        Assert.Null(exception);
    }

    private static async Task<Guid> CreateTestCustomerAsync(
        ICustomerRepository customerRepository,
        IUnitOfWork<ISampleOrdersModule> unitOfWork)
    {
        var customer = Customer.Create("Ship", null, "TestUser", null).Value;
        customerRepository.Add(customer);
        await unitOfWork.SaveChangesAsync();
        return customer.Id;
    }
}
