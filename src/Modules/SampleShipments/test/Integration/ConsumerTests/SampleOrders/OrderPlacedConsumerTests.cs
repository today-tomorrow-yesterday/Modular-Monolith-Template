using Dapper;
using Microsoft.Extensions.DependencyInjection;
using Modules.SampleOrders.IntegrationEvents;
using Modules.SampleShipments.Integration.Tests.ConsumerTests.Abstractions;
using ModularTemplate.Application.EventBus;
using Npgsql;

namespace Modules.SampleShipments.Integration.Tests.ConsumerTests.SampleOrders;

/// <summary>
/// Verifies that OrderPlacedIntegrationEvent handler upserts an OrderCache row
/// in the cache.order_cache table.
/// </summary>
public class OrderPlacedConsumerTests(ConsumerTestFixture fixture)
    : ConsumerTestBase(fixture)
{
    [Fact]
    public async Task HandleAsync_OrderPlaced_UpsertsOrderCacheRow()
    {
        // Arrange
        var orderId = Guid.CreateVersion7();
        var customerId = Guid.CreateVersion7();
        var orderedAt = DateTime.UtcNow.AddMinutes(-5);

        var evt = new OrderPlacedIntegrationEvent(
            Id: Guid.CreateVersion7(),
            OccurredOnUtc: DateTime.UtcNow,
            OrderId: orderId,
            CustomerId: customerId,
            Lines: [new OrderLineDto(Guid.CreateVersion7(), 1, 100m, "USD")],
            TotalPrice: 100m,
            Currency: "USD",
            Status: "Pending",
            OrderedAtUtc: orderedAt);

        using var scope = Fixture.Services.CreateScope();
        var handler = scope.ServiceProvider
            .GetRequiredService<IIntegrationEventHandler<OrderPlacedIntegrationEvent>>();

        // Act
        await handler.HandleAsync(evt);

        // Assert — row exists in cache.order_cache
        await using var conn = new NpgsqlConnection(Fixture.ResolvedConnectionString);
        var row = await conn.QuerySingleOrDefaultAsync(
            "SELECT ref_order_id, customer_id, status FROM cache.order_cache WHERE ref_order_id = @orderId",
            new { orderId });

        Assert.NotNull(row);
        Assert.Equal(orderId, (Guid)row!.ref_order_id);
        Assert.Equal(customerId, (Guid)row.customer_id);
        Assert.Equal("Pending", (string)row.status);
    }

    [Fact]
    public async Task HandleAsync_OrderPlaced_WithUnknownOrderId_IsIdempotent()
    {
        // Arrange — same event dispatched twice
        var orderId = Guid.CreateVersion7();

        var evt = new OrderPlacedIntegrationEvent(
            Id: Guid.CreateVersion7(),
            OccurredOnUtc: DateTime.UtcNow,
            OrderId: orderId,
            CustomerId: Guid.CreateVersion7(),
            Lines: [],
            TotalPrice: 0m,
            Currency: "USD",
            Status: "Pending",
            OrderedAtUtc: DateTime.UtcNow);

        using var scope = Fixture.Services.CreateScope();
        var handler = scope.ServiceProvider
            .GetRequiredService<IIntegrationEventHandler<OrderPlacedIntegrationEvent>>();

        // Act — handle twice (simulates at-least-once delivery)
        await handler.HandleAsync(evt);
        await handler.HandleAsync(evt);

        // Assert — upsert produces exactly one row
        await using var conn = new NpgsqlConnection(Fixture.ResolvedConnectionString);
        var count = await conn.ExecuteScalarAsync<int>(
            "SELECT COUNT(*) FROM cache.order_cache WHERE ref_order_id = @orderId",
            new { orderId });

        Assert.Equal(1, count);
    }
}
