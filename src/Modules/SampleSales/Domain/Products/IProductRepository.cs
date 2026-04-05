using ModularTemplate.Domain;

namespace Modules.SampleSales.Domain.Products;

public interface IProductRepository : IRepository<Product, Guid>
{
}
