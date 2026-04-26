using Modules.SampleShipments.Domain;
using Modules.SampleShipments.Domain.Shipments;
using ModularTemplate.Application.Messaging;
using ModularTemplate.Application.Persistence;
using ModularTemplate.Domain;
using ModularTemplate.Domain.Results;

namespace Modules.SampleShipments.Application.Shipments.CancelShipment;

internal sealed class CancelShipmentCommandHandler(
    IShipmentRepository shipmentRepository,
    IUnitOfWork<ISampleShipmentsModule> unitOfWork,
    IDateTimeProvider dateTimeProvider)
    : ICommandHandler<CancelShipmentCommand>
{
    public async Task<Result> Handle(
        CancelShipmentCommand request,
        CancellationToken cancellationToken)
    {
        var shipment = await shipmentRepository.GetByIdAsync(request.Id, cancellationToken);

        if (shipment is null)
        {
            return Result.Failure(ShipmentErrors.NotFound(request.Id));
        }

        // Handler resolves the timestamp — never DateTime.UtcNow in domain methods
        var cancelledAtUtc = request.CancelledAtUtc ?? dateTimeProvider.UtcNow;

        var result = shipment.Cancel(cancelledAtUtc);

        if (result.IsFailure)
        {
            return result;
        }

        await unitOfWork.SaveChangesAsync(cancellationToken);

        return Result.Success();
    }
}
