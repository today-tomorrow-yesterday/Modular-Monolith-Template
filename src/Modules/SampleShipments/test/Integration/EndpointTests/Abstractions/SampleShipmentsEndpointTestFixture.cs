using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using ModularTemplate.Application.Caching;
using Modules.SampleShipments.Domain.OrderCache;
using Modules.SampleShipments.Integration.Tests.Shared;

namespace Modules.SampleShipments.Integration.Tests.EndpointTests.Abstractions;

/// <summary>
/// Fixture for SampleShipments endpoint tests.
/// Seeds the OrderCache with a deterministic test order so endpoint tests
/// can create shipments without needing a live SampleOrders module.
/// </summary>
public class SampleShipmentsEndpointTestFixture : SampleShipmentsTestFixtureBase
{
    // Deterministic test GUID — used as RefOrderId, stable across test runs
    public static readonly Guid TestOrderId = new("00000001-0000-0000-0000-000000000001");
    public static readonly Guid TestCustomerId = new("00000002-0000-0000-0000-000000000001");

    protected override async Task SeedReferenceDataAsync(IServiceScope scope)
    {
        var db = scope.ServiceProvider.GetRequiredService<IOrderCacheWriter>();
        var cacheWriteScope = scope.ServiceProvider.GetRequiredService<ICacheWriteScope>();

        using (cacheWriteScope.AllowWrites())
        {
            // IOrderCacheWriter.UpsertAsync is idempotent — safe to call every reset
            await db.UpsertAsync(new OrderCache
            {
                RefOrderId = TestOrderId,
                CustomerId = TestCustomerId,
                Status = "Pending",
                ShipToName = "Test User",
                ShipToAddressLine1 = "123 Test St",
                ShipToAddressLine2 = null,
                ShipToCity = "Springfield",
                ShipToState = "IL",
                ShipToPostalCode = "62701",
                ShipToCountry = "US",
                OrderedAtUtc = DateTime.UtcNow.AddDays(-1),
                LastSyncedAtUtc = DateTime.UtcNow
            });
        }
    }
}
