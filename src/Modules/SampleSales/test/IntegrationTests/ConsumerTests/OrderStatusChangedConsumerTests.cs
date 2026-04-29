using Dapper;
using Microsoft.Extensions.DependencyInjection;
using Modules.SampleOrders.IntegrationEvents;
using Modules.SampleSales.Domain.OrdersCache;
using Modules.SampleSales.IntegrationTests.ConsumerTests.Abstractions;
using ModularTemplate.Application.Caching;
using ModularTemplate.Application.EventBus;
using Npgsql;

namespace Modules.SampleSales.IntegrationTests.ConsumerTests;

/// <summary>
/// Verifies that OrderStatusChangedIntegrationEvent handler updates an existing OrderCache row.
/// </summary>
public class OrderStatusChangedConsumerTests(ConsumerTestFixture fixture)
    : ConsumerTestBase(fixture)
{
    [Fact]
    public async Task HandleAsync_OrderStatusChanged_UpdatesCacheRowStatus()
    {
        // Arrange — seed an existing OrderCache row
        var orderId = Guid.CreateVersion7();
        var customerId = Guid.CreateVersion7();

        using (var seedScope = Fixture.Services.CreateScope())
        {
            var writer = seedScope.ServiceProvider.GetRequiredService<IOrderCacheWriter>();
            var writeScope = seedScope.ServiceProvider.GetRequiredService<ICacheWriteScope>();
            using (writeScope.AllowWrites())
            {
                await writer.UpsertAsync(new OrderCache
                {
                    Id = Guid.CreateVersion7(),
                    RefOrderId = orderId,
                    RefCustomerId = customerId,
                    TotalPrice = 99.98m,
                    Currency = "USD",
                    Status = "Pending",
                    OrderedAtUtc = DateTime.UtcNow.AddMinutes(-10),
                    LastSyncedAtUtc = DateTime.UtcNow.AddMinutes(-10)
                });
            }
        }

        var evt = new OrderStatusChangedIntegrationEvent(
            Id: Guid.CreateVersion7(),
            OccurredOnUtc: DateTime.UtcNow,
            OrderId: orderId,
            NewStatus: "Confirmed");

        using var scope = Fixture.Services.CreateScope();
        var handler = scope.ServiceProvider
            .GetRequiredService<IIntegrationEventHandler<OrderStatusChangedIntegrationEvent>>();

        // Act
        await handler.HandleAsync(evt);

        // Assert — status updated
        await using var conn = new NpgsqlConnection(Fixture.ResolvedConnectionString);
        var status = await conn.ExecuteScalarAsync<string>(
            "SELECT status FROM cache.orders_cache WHERE ref_order_id = @orderId",
            new { orderId });

        Assert.Equal("Confirmed", status);
    }

    [Fact]
    public async Task HandleAsync_OrderStatusChanged_WithNoExistingRow_DoesNotThrow()
    {
        // Handler skips gracefully when no cache row exists (logs a warning)
        var evt = new OrderStatusChangedIntegrationEvent(
            Id: Guid.CreateVersion7(),
            OccurredOnUtc: DateTime.UtcNow,
            OrderId: Guid.CreateVersion7(), // non-existent order
            NewStatus: "Confirmed");

        using var scope = Fixture.Services.CreateScope();
        var handler = scope.ServiceProvider
            .GetRequiredService<IIntegrationEventHandler<OrderStatusChangedIntegrationEvent>>();

        // Act & Assert — should not throw (handler returns early with a warning log)
        var exception = await Record.ExceptionAsync(() => handler.HandleAsync(evt));
        Assert.Null(exception);
    }

    [Fact]
    public async Task HandleAsync_OrderStatusChanged_DoesNotCreateNewRow_WhenNoneExists()
    {
        // Arrange — no pre-existing cache row
        var orderId = Guid.CreateVersion7();
        var evt = new OrderStatusChangedIntegrationEvent(
            Id: Guid.CreateVersion7(),
            OccurredOnUtc: DateTime.UtcNow,
            OrderId: orderId,
            NewStatus: "Shipped");

        using var scope = Fixture.Services.CreateScope();
        var handler = scope.ServiceProvider
            .GetRequiredService<IIntegrationEventHandler<OrderStatusChangedIntegrationEvent>>();

        // Act
        await handler.HandleAsync(evt);

        // Assert — no row was created (handler skips when existing is null)
        await using var conn = new NpgsqlConnection(Fixture.ResolvedConnectionString);
        var count = await conn.ExecuteScalarAsync<int>(
            "SELECT COUNT(*) FROM cache.orders_cache WHERE ref_order_id = @orderId",
            new { orderId });

        Assert.Equal(0, count);
    }
}
