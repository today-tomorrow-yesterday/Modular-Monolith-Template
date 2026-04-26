using Microsoft.EntityFrameworkCore;
using Modules.SampleShipments.Domain.OrderCache;
using ModularTemplate.Infrastructure.Caching;

namespace Modules.SampleShipments.Infrastructure.Persistence.Repositories;

internal sealed class OrderCacheRepository(ShipmentsDbContext dbContext)
    : CacheReadRepository<OrderCache, Guid, ShipmentsDbContext>(dbContext),
      IOrderCacheRepository,
      IOrderCacheWriter
{
    public async Task<OrderCache?> GetByOrderIdAsync(
        Guid orderId,
        CancellationToken cancellationToken = default)
    {
        return await DbSet
            .FirstOrDefaultAsync(e => e.RefOrderId == orderId, cancellationToken);
    }

    public async Task UpsertAsync(OrderCache cache, CancellationToken cancellationToken = default)
    {
        var existing = await DbSet
            .FirstOrDefaultAsync(e => e.RefOrderId == cache.RefOrderId, cancellationToken);

        if (existing is null)
        {
            DbSet.Add(cache);
        }
        else
        {
            existing.CustomerId = cache.CustomerId;
            existing.Status = cache.Status;
            existing.ShipToName = cache.ShipToName;
            existing.ShipToAddressLine1 = cache.ShipToAddressLine1;
            existing.ShipToAddressLine2 = cache.ShipToAddressLine2;
            existing.ShipToCity = cache.ShipToCity;
            existing.ShipToState = cache.ShipToState;
            existing.ShipToPostalCode = cache.ShipToPostalCode;
            existing.ShipToCountry = cache.ShipToCountry;
            existing.OrderedAtUtc = cache.OrderedAtUtc;
            existing.LastSyncedAtUtc = cache.LastSyncedAtUtc;
        }

        await DbContext.SaveChangesAsync(cancellationToken);
    }
}
