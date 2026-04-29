using Microsoft.EntityFrameworkCore;
using Modules.SampleSales.Domain.Products;
using ModularTemplate.Infrastructure.Persistence;
using System.Linq.Expressions;

namespace Modules.SampleSales.Infrastructure.Persistence.Repositories;

internal sealed class ProductRepository(SampleDbContext dbContext)
    : Repository<Product, Guid, SampleDbContext>(dbContext), IProductRepository
{
    protected override Expression<Func<Product, Guid>> IdSelector => entity => entity.Id;

    public override async Task<Product?> GetByIdAsync(Guid id, CancellationToken cancellationToken = default)
        => await DbSet.FirstOrDefaultAsync(p => p.Id == id, cancellationToken);

    public override async Task<IReadOnlyCollection<Product>> GetAllAsync(int? limit = 100, CancellationToken cancellationToken = default)
    {
        IQueryable<Product> query = DbSet.AsNoTracking().OrderByDescending(p => p.CreatedAtUtc);

        if (limit.HasValue)
        {
            query = query.Take(limit.Value);
        }

        return await query.ToListAsync(cancellationToken);
    }
}
