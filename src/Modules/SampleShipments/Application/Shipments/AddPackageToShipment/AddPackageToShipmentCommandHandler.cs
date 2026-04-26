using Modules.SampleShipments.Domain;
using Modules.SampleShipments.Domain.Shipments;
using ModularTemplate.Application.Messaging;
using ModularTemplate.Application.Persistence;
using ModularTemplate.Domain.Results;

namespace Modules.SampleShipments.Application.Shipments.AddPackageToShipment;

internal sealed class AddPackageToShipmentCommandHandler(
    IShipmentRepository shipmentRepository,
    IUnitOfWork<ISampleShipmentsModule> unitOfWork)
    : ICommandHandler<AddPackageToShipmentCommand>
{
    public async Task<Result> Handle(
        AddPackageToShipmentCommand request,
        CancellationToken cancellationToken)
    {
        var shipment = await shipmentRepository.GetByIdAsync(request.ShipmentId, cancellationToken);

        if (shipment is null)
        {
            return Result.Failure(ShipmentErrors.NotFound(request.ShipmentId));
        }

        var result = shipment.AddPackage(
            request.TrackingNumber,
            request.WeightLbs,
            request.LengthIn,
            request.WidthIn,
            request.HeightIn,
            request.DeclaredValueUsd);

        if (result.IsFailure)
        {
            return result;
        }

        await unitOfWork.SaveChangesAsync(cancellationToken);

        return Result.Success();
    }
}
