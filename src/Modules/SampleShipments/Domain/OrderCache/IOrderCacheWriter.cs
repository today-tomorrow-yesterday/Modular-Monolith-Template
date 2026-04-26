namespace Modules.SampleShipments.Domain.OrderCache;

public interface IOrderCacheWriter
{
    Task UpsertAsync(OrderCache cache, CancellationToken cancellationToken = default);
}
