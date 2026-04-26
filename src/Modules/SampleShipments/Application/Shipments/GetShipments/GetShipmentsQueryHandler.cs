using Modules.SampleShipments.Domain.Shipments;
using ModularTemplate.Application.Messaging;
using ModularTemplate.Domain.Results;

namespace Modules.SampleShipments.Application.Shipments.GetShipments;

internal sealed class GetShipmentsQueryHandler(
    IShipmentRepository shipmentRepository)
    : IQueryHandler<GetShipmentsQuery, IReadOnlyCollection<ShipmentSummaryResponse>>
{
    public async Task<Result<IReadOnlyCollection<ShipmentSummaryResponse>>> Handle(
        GetShipmentsQuery request,
        CancellationToken cancellationToken)
    {
        var shipments = await shipmentRepository.GetAllAsync(
            request.OrderId,
            request.Status,
            cancellationToken);

        var response = shipments
            .Select(s => new ShipmentSummaryResponse(
                s.Id,
                s.RefOrderId,
                s.Carrier,
                s.ServiceLevel,
                s.Status,
                s.ShipToName,
                s.ShipToCity,
                s.ShipToState,
                s.ShipToCountry,
                s.EstimatedDeliveryDate,
                s.Packages.Count,
                s.CreatedAtUtc))
            .ToList()
            .AsReadOnly();

        return Result.Success<IReadOnlyCollection<ShipmentSummaryResponse>>(response);
    }
}
