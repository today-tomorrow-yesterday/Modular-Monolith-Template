using ModularTemplate.Domain.Entities;

namespace Modules.SampleShipments.Domain.Shipments;

/// <summary>
/// A carrier scan checkpoint in a package's journey. Append-only — never modified after creation.
/// </summary>
public sealed class TrackingEvent : Entity
{
    private TrackingEvent() { }

    public Guid ShipmentPackageId { get; private set; }

    public ShipmentStatus Status { get; private set; }

    public string Description { get; private set; } = string.Empty;

    public string? LocationCity { get; private set; }

    public string? LocationState { get; private set; }

    public string? LocationCountry { get; private set; }

    public DateTime OccurredAtUtc { get; private set; }

    internal static TrackingEvent Create(
        Guid shipmentPackageId,
        ShipmentStatus status,
        string description,
        string? locationCity,
        string? locationState,
        string? locationCountry,
        DateTime occurredAtUtc)
    {
        return new TrackingEvent
        {
            ShipmentPackageId = shipmentPackageId,
            Status = status,
            Description = description,
            LocationCity = locationCity,
            LocationState = locationState,
            LocationCountry = locationCountry,
            OccurredAtUtc = occurredAtUtc
        };
    }
}
