using Microsoft.EntityFrameworkCore;
using Modules.SampleSales.Domain.OrdersCache;
using ModularTemplate.Infrastructure.Caching;

namespace Modules.SampleSales.Infrastructure.Persistence.Repositories;

internal sealed class OrderCacheRepository(SampleDbContext dbContext)
    : CacheReadRepository<OrderCache, SampleDbContext>(dbContext),
      IOrderCacheRepository,
      IOrderCacheWriter
{
    public override async Task<IReadOnlyCollection<OrderCache>> GetAllAsync(
        int? limit = 100,
        CancellationToken cancellationToken = default)
    {
        IQueryable<OrderCache> query = DbSet.OrderByDescending(o => o.OrderedAtUtc);

        if (limit.HasValue)
        {
            query = query.Take(limit.Value);
        }

        return await query.ToListAsync(cancellationToken);
    }

    public async Task<OrderCache?> GetByRefOrderIdAsync(
        Guid refOrderId,
        CancellationToken cancellationToken = default)
    {
        return await DbSet.FirstOrDefaultAsync(o => o.RefOrderId == refOrderId, cancellationToken);
    }

    public async Task<IReadOnlyCollection<OrderCache>> GetByCustomerIdAsync(
        Guid customerId,
        CancellationToken cancellationToken = default)
    {
        return await DbSet
            .Where(o => o.RefCustomerId == customerId)
            .OrderByDescending(o => o.OrderedAtUtc)
            .ToListAsync(cancellationToken);
    }

    public async Task UpsertAsync(OrderCache orderCache, CancellationToken cancellationToken = default)
    {
        var existing = await DbSet
            .FirstOrDefaultAsync(o => o.RefOrderId == orderCache.RefOrderId, cancellationToken);

        if (existing is null)
        {
            DbSet.Add(orderCache);
        }
        else
        {
            existing.RefCustomerId = orderCache.RefCustomerId;
            existing.TotalPrice = orderCache.TotalPrice;
            existing.Currency = orderCache.Currency;
            existing.Status = orderCache.Status;
            existing.OrderedAtUtc = orderCache.OrderedAtUtc;
            existing.LastSyncedAtUtc = orderCache.LastSyncedAtUtc;
        }

        await DbContext.SaveChangesAsync(cancellationToken);
    }
}
