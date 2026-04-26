using Modules.SampleShipments.Domain;
using Modules.SampleShipments.Domain.Shipments;
using ModularTemplate.Application.Messaging;
using ModularTemplate.Application.Persistence;
using ModularTemplate.Domain;
using ModularTemplate.Domain.Results;

namespace Modules.SampleShipments.Application.Shipments.UpdateShipmentStatus;

internal sealed class UpdateShipmentStatusCommandHandler(
    IShipmentRepository shipmentRepository,
    IUnitOfWork<ISampleShipmentsModule> unitOfWork,
    IDateTimeProvider dateTimeProvider)
    : ICommandHandler<UpdateShipmentStatusCommand>
{
    public async Task<Result> Handle(
        UpdateShipmentStatusCommand request,
        CancellationToken cancellationToken)
    {
        var shipment = await shipmentRepository.GetByIdAsync(request.Id, cancellationToken);

        if (shipment is null)
        {
            return Result.Failure(ShipmentErrors.NotFound(request.Id));
        }

        // Handler resolves the timestamp — never DateTime.UtcNow in domain methods
        var occurredAtUtc = request.OccurredAtUtc ?? dateTimeProvider.UtcNow;

        var result = shipment.TransitionToWithEstimatedDelivery(
            request.NewStatus,
            request.TrackingDescription,
            request.EstimatedDeliveryDate,
            occurredAtUtc);

        if (result.IsFailure)
        {
            return result;
        }

        await unitOfWork.SaveChangesAsync(cancellationToken);

        return Result.Success();
    }
}
