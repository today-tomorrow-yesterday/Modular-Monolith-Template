using Modules.SampleOrders.Domain;
using Modules.SampleOrders.Domain.Orders;
using ModularTemplate.Application.Exceptions;
using ModularTemplate.Application.Messaging;
using ModularTemplate.Application.Persistence;
using ModularTemplate.Domain.Results;

namespace Modules.SampleOrders.Application.Orders.DeleteOrder;

internal sealed class DeleteOrderCommandHandler(
    IOrderRepository orderRepository,
    IUnitOfWork<ISampleOrdersModule> unitOfWork)
    : ICommandHandler<DeleteOrderCommand>
{
    public async Task<Result> Handle(
        DeleteOrderCommand request,
        CancellationToken cancellationToken)
    {
        var order = await orderRepository.GetByIdAsync(request.OrderId, cancellationToken);

        if (order is null)
        {
            throw new EntityNotFoundException(OrderErrors.NotFound(request.OrderId));
        }

        orderRepository.Remove(order);

        await unitOfWork.SaveChangesAsync(cancellationToken);

        return Result.Success();
    }
}
