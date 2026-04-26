using ModularTemplate.Domain;

namespace Modules.SampleShipments.Domain.Shipments;

public interface IShipmentRepository : IRepository<Shipment, Guid>
{
    new Task<Shipment?> GetByIdAsync(Guid id, CancellationToken ct = default);

    Task<IReadOnlyCollection<Shipment>> GetByOrderIdAsync(Guid orderId, CancellationToken ct = default);

    Task<IReadOnlyCollection<Shipment>> GetAllAsync(Guid? orderId, ShipmentStatus? status, CancellationToken ct = default);

    Task<bool> HasActiveShipmentForOrderAsync(Guid orderId, CancellationToken ct = default);
}
