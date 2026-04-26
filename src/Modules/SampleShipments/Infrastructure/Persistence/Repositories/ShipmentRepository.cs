using Microsoft.EntityFrameworkCore;
using Modules.SampleShipments.Domain.Shipments;
using ModularTemplate.Infrastructure.Persistence;
using System.Linq.Expressions;

namespace Modules.SampleShipments.Infrastructure.Persistence.Repositories;

internal sealed class ShipmentRepository(ShipmentsDbContext dbContext)
    : Repository<Shipment, Guid, ShipmentsDbContext>(dbContext), IShipmentRepository
{
    protected override Expression<Func<Shipment, Guid>> IdSelector => entity => entity.Id;

    public override async Task<Shipment?> GetByIdAsync(Guid id, CancellationToken cancellationToken = default)
    {
        return await DbSet
            .Include(s => s.Packages)
                .ThenInclude(p => p.TrackingEvents)
            .FirstOrDefaultAsync(s => s.Id == id, cancellationToken);
    }

    public async Task<IReadOnlyCollection<Shipment>> GetByOrderIdAsync(
        Guid orderId,
        CancellationToken cancellationToken = default)
    {
        return await DbSet
            .Include(s => s.Packages)
                .ThenInclude(p => p.TrackingEvents)
            .AsNoTracking()
            .Where(s => s.RefOrderId == orderId)
            .OrderByDescending(s => s.CreatedAtUtc)
            .ToListAsync(cancellationToken);
    }

    public async Task<IReadOnlyCollection<Shipment>> GetAllAsync(
        Guid? orderId,
        ShipmentStatus? status,
        CancellationToken cancellationToken = default)
    {
        IQueryable<Shipment> query = DbSet
            .Include(s => s.Packages)
            .AsNoTracking();

        if (orderId.HasValue)
        {
            query = query.Where(s => s.RefOrderId == orderId.Value);
        }

        if (status.HasValue)
        {
            query = query.Where(s => s.Status == status.Value);
        }

        return await query
            .OrderByDescending(s => s.CreatedAtUtc)
            .ToListAsync(cancellationToken);
    }

    public async Task<bool> HasActiveShipmentForOrderAsync(
        Guid orderId,
        CancellationToken cancellationToken = default)
    {
        return await DbSet
            .AnyAsync(
                s => s.RefOrderId == orderId && s.Status != ShipmentStatus.Cancelled,
                cancellationToken);
    }
}
