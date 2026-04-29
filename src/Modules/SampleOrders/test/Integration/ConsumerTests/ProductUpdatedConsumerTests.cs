using Dapper;
using Microsoft.Extensions.DependencyInjection;
using Modules.SampleOrders.Domain.ProductsCache;
using Modules.SampleOrders.Integration.Tests.ConsumerTests.Abstractions;
using Modules.SampleSales.IntegrationEvents;
using ModularTemplate.Application.Caching;
using ModularTemplate.Application.EventBus;
using Npgsql;

namespace Modules.SampleOrders.Integration.Tests.ConsumerTests;

/// <summary>
/// Verifies that ProductUpdatedIntegrationEvent handler upserts a ProductCache row
/// and correctly reflects updated fields including IsActive.
/// </summary>
public class ProductUpdatedConsumerTests(ConsumerTestFixture fixture)
    : ConsumerTestBase(fixture)
{
    [Fact]
    public async Task HandleAsync_ProductUpdated_UpsertsNewProductCacheRow()
    {
        // Arrange — no pre-existing cache row
        var productId = Guid.CreateVersion7();
        var evt = new ProductUpdatedIntegrationEvent(
            Id: Guid.CreateVersion7(),
            OccurredOnUtc: DateTime.UtcNow,
            ProductId: productId,
            Name: "Updated Widget",
            Description: "Updated description",
            Price: 79.99m,
            IsActive: true);

        using var scope = Fixture.Services.CreateScope();
        var handler = scope.ServiceProvider
            .GetRequiredService<IIntegrationEventHandler<ProductUpdatedIntegrationEvent>>();

        // Act
        await handler.HandleAsync(evt);

        // Assert
        await using var conn = new NpgsqlConnection(Fixture.ResolvedConnectionString);
        var row = await conn.QuerySingleOrDefaultAsync(
            "SELECT name, price, is_active FROM cache.products_cache WHERE ref_product_id = @productId",
            new { productId });

        Assert.NotNull(row);
        Assert.Equal("Updated Widget", (string)row!.name);
        Assert.Equal(79.99m, (decimal)row.price);
        Assert.True((bool)row.is_active);
    }

    [Fact]
    public async Task HandleAsync_ProductUpdated_UpdatesExistingCacheRow()
    {
        // Arrange — seed an existing cache row
        var productId = Guid.CreateVersion7();
        using (var seedScope = Fixture.Services.CreateScope())
        {
            var writer = seedScope.ServiceProvider.GetRequiredService<IProductCacheWriter>();
            var writeScope = seedScope.ServiceProvider.GetRequiredService<ICacheWriteScope>();
            using (writeScope.AllowWrites())
            {
                await writer.UpsertAsync(new ProductCache
                {
                    Id = Guid.CreateVersion7(),
                    RefProductId = productId,
                    Name = "Old Name",
                    Price = 10m,
                    IsActive = true,
                    LastSyncedAtUtc = DateTime.UtcNow.AddHours(-1)
                });
            }
        }

        var evt = new ProductUpdatedIntegrationEvent(
            Id: Guid.CreateVersion7(),
            OccurredOnUtc: DateTime.UtcNow,
            ProductId: productId,
            Name: "New Name",
            Description: null,
            Price: 20m,
            IsActive: false);

        using var scope = Fixture.Services.CreateScope();
        var handler = scope.ServiceProvider
            .GetRequiredService<IIntegrationEventHandler<ProductUpdatedIntegrationEvent>>();

        // Act
        await handler.HandleAsync(evt);

        // Assert — row updated, not duplicated
        await using var conn = new NpgsqlConnection(Fixture.ResolvedConnectionString);
        var count = await conn.ExecuteScalarAsync<int>(
            "SELECT COUNT(*) FROM cache.products_cache WHERE ref_product_id = @productId",
            new { productId });
        Assert.Equal(1, count);

        var row = await conn.QuerySingleAsync(
            "SELECT name, price, is_active FROM cache.products_cache WHERE ref_product_id = @productId",
            new { productId });
        Assert.Equal("New Name", (string)row.name);
        Assert.Equal(20m, (decimal)row.price);
        Assert.False((bool)row.is_active);
    }
}
