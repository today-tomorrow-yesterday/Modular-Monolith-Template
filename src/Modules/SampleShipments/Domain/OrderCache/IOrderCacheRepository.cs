namespace Modules.SampleShipments.Domain.OrderCache;

public interface IOrderCacheRepository
{
    Task<OrderCache?> GetByOrderIdAsync(Guid orderId, CancellationToken ct = default);
}
