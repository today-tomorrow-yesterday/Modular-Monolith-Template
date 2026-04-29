using Dapper;
using Microsoft.Extensions.DependencyInjection;
using Modules.SampleOrders.Integration.Tests.ConsumerTests.Abstractions;
using Modules.SampleSales.IntegrationEvents;
using ModularTemplate.Application.EventBus;
using Npgsql;

namespace Modules.SampleOrders.Integration.Tests.ConsumerTests;

/// <summary>
/// Verifies that ProductCreatedIntegrationEvent handler upserts a ProductCache row.
/// </summary>
public class ProductCreatedConsumerTests(ConsumerTestFixture fixture)
    : ConsumerTestBase(fixture)
{
    [Fact]
    public async Task HandleAsync_ProductCreated_UpsertsProductCacheRow()
    {
        // Arrange
        var productId = Guid.CreateVersion7();
        var evt = new ProductCreatedIntegrationEvent(
            Id: Guid.CreateVersion7(),
            OccurredOnUtc: DateTime.UtcNow,
            ProductId: productId,
            Name: "Widget Pro",
            Description: "A high-quality widget",
            Price: 49.99m);

        using var scope = Fixture.Services.CreateScope();
        var handler = scope.ServiceProvider
            .GetRequiredService<IIntegrationEventHandler<ProductCreatedIntegrationEvent>>();

        // Act
        await handler.HandleAsync(evt);

        // Assert — row exists in cache.products_cache
        await using var conn = new NpgsqlConnection(Fixture.ResolvedConnectionString);
        var row = await conn.QuerySingleOrDefaultAsync(
            "SELECT ref_product_id, name, description, price, is_active " +
            "FROM cache.products_cache WHERE ref_product_id = @productId",
            new { productId });

        Assert.NotNull(row);
        Assert.Equal(productId, (Guid)row!.ref_product_id);
        Assert.Equal("Widget Pro", (string)row.name);
        Assert.Equal("A high-quality widget", (string)row.description);
        Assert.Equal(49.99m, (decimal)row.price);
        Assert.True((bool)row.is_active);
    }

    [Fact]
    public async Task HandleAsync_ProductCreated_IsIdempotent()
    {
        // Arrange — same event called twice
        var productId = Guid.CreateVersion7();
        var evt = new ProductCreatedIntegrationEvent(
            Id: Guid.CreateVersion7(),
            OccurredOnUtc: DateTime.UtcNow,
            ProductId: productId,
            Name: "Idempotent Widget",
            Description: null,
            Price: 9.99m);

        using var scope = Fixture.Services.CreateScope();
        var handler = scope.ServiceProvider
            .GetRequiredService<IIntegrationEventHandler<ProductCreatedIntegrationEvent>>();

        // Act — call twice
        await handler.HandleAsync(evt);
        await handler.HandleAsync(evt);

        // Assert — only one row exists
        await using var conn = new NpgsqlConnection(Fixture.ResolvedConnectionString);
        var count = await conn.ExecuteScalarAsync<int>(
            "SELECT COUNT(*) FROM cache.products_cache WHERE ref_product_id = @productId",
            new { productId });

        Assert.Equal(1, count);
    }
}
