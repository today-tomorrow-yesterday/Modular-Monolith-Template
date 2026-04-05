using ModularTemplate.Domain;

namespace Modules.SampleOrders.Domain.Orders;

public interface IOrderRepository : IRepository<Order, Guid>
{
    Task<IReadOnlyCollection<Order>> GetByProductIdAsync(int productId, CancellationToken cancellationToken = default);

    Task<IReadOnlyCollection<Order>> GetByCustomerIdAsync(Guid customerId, CancellationToken cancellationToken = default);
}
