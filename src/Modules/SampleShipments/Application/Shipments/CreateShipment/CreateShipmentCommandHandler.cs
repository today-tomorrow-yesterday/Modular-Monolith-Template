using Modules.SampleShipments.Domain;
using Modules.SampleShipments.Domain.OrderCache;
using Modules.SampleShipments.Domain.Shipments;
using ModularTemplate.Application.Messaging;
using ModularTemplate.Application.Persistence;
using ModularTemplate.Domain.Results;

namespace Modules.SampleShipments.Application.Shipments.CreateShipment;

internal sealed class CreateShipmentCommandHandler(
    IOrderCacheRepository orderCacheRepository,
    IShipmentRepository shipmentRepository,
    IUnitOfWork<ISampleShipmentsModule> unitOfWork)
    : ICommandHandler<CreateShipmentCommand, Guid>
{
    public async Task<Result<Guid>> Handle(
        CreateShipmentCommand request,
        CancellationToken cancellationToken)
    {
        // Verify order exists in local cache
        var order = await orderCacheRepository.GetByOrderIdAsync(request.OrderId, cancellationToken);

        if (order is null)
        {
            return Result.Failure<Guid>(ShipmentErrors.OrderNotFound);
        }

        // Check for existing active (non-cancelled) shipment for this order
        var hasActive = await shipmentRepository.HasActiveShipmentForOrderAsync(request.OrderId, cancellationToken);

        if (hasActive)
        {
            return Result.Failure<Guid>(ShipmentErrors.OrderAlreadyHasActiveShipment);
        }

        var shipmentResult = Shipment.Create(
            request.OrderId,
            request.Carrier,
            request.ServiceLevel,
            request.ShipToName,
            request.ShipToAddressLine1,
            request.ShipToAddressLine2,
            request.ShipToCity,
            request.ShipToState,
            request.ShipToPostalCode,
            request.ShipToCountry,
            request.EstimatedDeliveryDate);

        if (shipmentResult.IsFailure)
        {
            return Result.Failure<Guid>(shipmentResult.Error);
        }

        var shipment = shipmentResult.Value;

        shipmentRepository.Add(shipment);

        await unitOfWork.SaveChangesAsync(cancellationToken);

        return shipment.Id;
    }
}
