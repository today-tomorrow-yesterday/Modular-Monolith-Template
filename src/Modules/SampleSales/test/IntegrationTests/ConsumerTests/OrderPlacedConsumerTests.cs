using Dapper;
using Microsoft.Extensions.DependencyInjection;
using Modules.SampleOrders.IntegrationEvents;
using Modules.SampleSales.IntegrationTests.ConsumerTests.Abstractions;
using ModularTemplate.Application.EventBus;
using Npgsql;

namespace Modules.SampleSales.IntegrationTests.ConsumerTests;

/// <summary>
/// Verifies that OrderPlacedIntegrationEvent handler upserts an OrderCache row in the sample schema.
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
            Lines:
            [
                new OrderLineDto(Guid.CreateVersion7(), 2, 49.99m, "USD")
            ],
            TotalPrice: 99.98m,
            Currency: "USD",
            Status: "Pending",
            OrderedAtUtc: orderedAt);

        using var scope = Fixture.Services.CreateScope();
        var handler = scope.ServiceProvider
            .GetRequiredService<IIntegrationEventHandler<OrderPlacedIntegrationEvent>>();

        // Act
        await handler.HandleAsync(evt);

        // Assert — row exists in cache.orders_cache
        await using var conn = new NpgsqlConnection(Fixture.ResolvedConnectionString);
        var row = await conn.QuerySingleOrDefaultAsync(
            "SELECT ref_order_id, ref_customer_id, total_price, currency, status " +
            "FROM cache.orders_cache WHERE ref_order_id = @orderId",
            new { orderId });

        Assert.NotNull(row);
        Assert.Equal(orderId, (Guid)row!.ref_order_id);
        Assert.Equal(customerId, (Guid)row.ref_customer_id);
        Assert.Equal(99.98m, (decimal)row.total_price);
        Assert.Equal("USD", (string)row.currency);
        Assert.Equal("Pending", (string)row.status);
    }

    [Fact]
    public async Task HandleAsync_OrderPlaced_IsIdempotent()
    {
        // Arrange — same event called twice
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

        // Act — call twice
        await handler.HandleAsync(evt);
        await handler.HandleAsync(evt);

        // Assert — only one row
        await using var conn = new NpgsqlConnection(Fixture.ResolvedConnectionString);
        var count = await conn.ExecuteScalarAsync<int>(
            "SELECT COUNT(*) FROM cache.orders_cache WHERE ref_order_id = @orderId",
            new { orderId });

        Assert.Equal(1, count);
    }
}
