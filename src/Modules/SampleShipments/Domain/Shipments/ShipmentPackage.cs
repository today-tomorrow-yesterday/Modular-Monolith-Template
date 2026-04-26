using ModularTemplate.Domain.Entities;
using ModularTemplate.Domain.Results;

namespace Modules.SampleShipments.Domain.Shipments;

/// <summary>
/// One physical box within a shipment. Accumulates tracking events over time.
/// </summary>
public sealed class ShipmentPackage : Entity
{
    private readonly List<TrackingEvent> _trackingEvents = [];

    private ShipmentPackage() { }

    public Guid ShipmentId { get; private set; }

    public string TrackingNumber { get; private set; } = string.Empty;

    public decimal WeightLbs { get; private set; }

    public decimal LengthIn { get; private set; }

    public decimal WidthIn { get; private set; }

    public decimal HeightIn { get; private set; }

    public decimal? DeclaredValueUsd { get; private set; }

    public IReadOnlyCollection<TrackingEvent> TrackingEvents => _trackingEvents.AsReadOnly();

    internal static ShipmentPackage Create(
        Guid shipmentId,
        string trackingNumber,
        decimal weightLbs,
        decimal lengthIn,
        decimal widthIn,
        decimal heightIn,
        decimal? declaredValueUsd)
    {
        return new ShipmentPackage
        {
            ShipmentId = shipmentId,
            TrackingNumber = trackingNumber,
            WeightLbs = weightLbs,
            LengthIn = lengthIn,
            WidthIn = widthIn,
            HeightIn = heightIn,
            DeclaredValueUsd = declaredValueUsd
        };
    }

    internal Result AddTrackingEvent(
        ShipmentStatus status,
        string description,
        string? locationCity,
        string? locationState,
        string? locationCountry,
        DateTime occurredAtUtc)
    {
        var evt = TrackingEvent.Create(
            Id,
            status,
            description,
            locationCity,
            locationState,
            locationCountry,
            occurredAtUtc);

        _trackingEvents.Add(evt);

        return Result.Success();
    }
}
