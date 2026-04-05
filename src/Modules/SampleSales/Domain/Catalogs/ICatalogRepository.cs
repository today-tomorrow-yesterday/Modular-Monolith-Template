using ModularTemplate.Domain;

namespace Modules.SampleSales.Domain.Catalogs;

public interface ICatalogRepository : IRepository<Catalog, Guid>
{
    Task<IReadOnlyCollection<Catalog>> GetAllAsync(int? limit, int offset, CancellationToken cancellationToken = default);
}
