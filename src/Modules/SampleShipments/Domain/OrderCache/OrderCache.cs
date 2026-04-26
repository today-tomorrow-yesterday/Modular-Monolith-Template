using ModularTemplate.Domain.Auditing;
using ModularTemplate.Domain.Caching;
using ModularTemplate.Domain.Entities;

namespace Modules.SampleShipments.Domain.OrderCache;

/// <summary>
/// Cache entity representing orders from the SampleOrders module.
/// This is a read-only copy maintained via integration events.
/// </summary>
public sealed class OrderCache : Entity, ICacheProjection
{
    public Guid RefOrderId { get; set; }

    public Guid CustomerId { get; set; }

    public string Status { get; set; } = string.Empty;

    [SensitiveData]
    public string ShipToName { get; set; } = string.Empty;

    [SensitiveData]
    public string ShipToAddressLine1 { get; set; } = string.Empty;

    [SensitiveData]
    public string? ShipToAddressLine2 { get; set; }

    [SensitiveData]
    public string ShipToCity { get; set; } = string.Empty;

    [SensitiveData]
    public string ShipToState { get; set; } = string.Empty;

    [SensitiveData]
    public string ShipToPostalCode { get; set; } = string.Empty;

    public string ShipToCountry { get; set; } = string.Empty;

    public DateTime OrderedAtUtc { get; set; }

    public DateTime LastSyncedAtUtc { get; set; }
}
