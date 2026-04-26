using Modules.SampleShipments.Domain.Shipments;
using ModularTemplate.Application.Messaging;
using ModularTemplate.Domain.Results;

namespace Modules.SampleShipments.Application.Shipments.GetShipment;

internal sealed class GetShipmentQueryHandler(
    IShipmentRepository shipmentRepository)
    : IQueryHandler<GetShipmentQuery, ShipmentResponse>
{
    public async Task<Result<ShipmentResponse>> Handle(
        GetShipmentQuery request,
        CancellationToken cancellationToken)
    {
        var shipment = await shipmentRepository.GetByIdAsync(request.Id, cancellationToken);

        if (shipment is null)
        {
            return Result.Failure<ShipmentResponse>(ShipmentErrors.NotFound(request.Id));
        }

        var packages = shipment.Packages
            .Select(p => new ShipmentPackageResponse(
                p.Id,
                p.TrackingNumber,
                p.WeightLbs,
                p.LengthIn,
                p.WidthIn,
                p.HeightIn,
                p.DeclaredValueUsd,
                p.TrackingEvents
                    .OrderBy(e => e.OccurredAtUtc)
                    .Select(e => new TrackingEventResponse(
                        e.Id,
                        e.Status,
                        e.Description,
                        e.LocationCity,
                        e.LocationState,
                        e.LocationCountry,
                        e.OccurredAtUtc))
                    .ToList()
                    .AsReadOnly()))
            .ToList()
            .AsReadOnly();

        var response = new ShipmentResponse(
            shipment.Id,
            shipment.RefOrderId,
            shipment.Carrier,
            shipment.ServiceLevel,
            shipment.Status,
            shipment.ShipToName,
            shipment.ShipToAddressLine1,
            shipment.ShipToAddressLine2,
            shipment.ShipToCity,
            shipment.ShipToState,
            shipment.ShipToPostalCode,
            shipment.ShipToCountry,
            shipment.EstimatedDeliveryDate,
            shipment.CancelledAtUtc,
            packages,
            shipment.CreatedAtUtc,
            shipment.CreatedByUserId,
            shipment.ModifiedAtUtc,
            shipment.ModifiedByUserId);

        return response;
    }
}
