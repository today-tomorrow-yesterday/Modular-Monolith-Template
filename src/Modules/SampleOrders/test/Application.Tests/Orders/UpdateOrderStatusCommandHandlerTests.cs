using Modules.SampleOrders.Application.Orders.UpdateOrderStatus;
using Modules.SampleOrders.Domain;
using Modules.SampleOrders.Domain.Orders;
using ModularTemplate.Application.Exceptions;
using ModularTemplate.Application.Persistence;
using NSubstitute;
using Xunit;

namespace Modules.SampleOrders.Application.Tests.Orders;

public sealed class UpdateOrderStatusCommandHandlerTests
{
    private readonly IOrderRepository _orderRepository = Substitute.For<IOrderRepository>();
    private readonly IUnitOfWork<ISampleOrdersModule> _unitOfWork = Substitute.For<IUnitOfWork<ISampleOrdersModule>>();
    private readonly UpdateOrderStatusCommandHandler _sut;

    public UpdateOrderStatusCommandHandlerTests()
    {
        _sut = new UpdateOrderStatusCommandHandler(_orderRepository, _unitOfWork);
    }

    private static Order CreatePendingOrder()
    {
        return Order.Place(Guid.CreateVersion7(), DateTime.UtcNow).Value;
    }

    [Fact]
    public async Task Updates_status_and_saves_on_success()
    {
        // Arrange
        var order = CreatePendingOrder();
        var orderId = order.Id;

        _orderRepository
            .GetByIdAsync(orderId, Arg.Any<CancellationToken>())
            .Returns(order);

        var command = new UpdateOrderStatusCommand(orderId, OrderStatus.Confirmed);

        // Act
        var result = await _sut.Handle(command, CancellationToken.None);

        // Assert
        Assert.True(result.IsSuccess);
        Assert.Equal(OrderStatus.Confirmed, order.Status);
        await _unitOfWork.Received(1).SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Throws_EntityNotFoundException_when_order_not_found()
    {
        // Arrange
        var orderId = Guid.CreateVersion7();

        _orderRepository
            .GetByIdAsync(orderId, Arg.Any<CancellationToken>())
            .Returns((Order?)null);

        var command = new UpdateOrderStatusCommand(orderId, OrderStatus.Confirmed);

        // Act & Assert
        await Assert.ThrowsAsync<EntityNotFoundException>(
            () => _sut.Handle(command, CancellationToken.None));

        await _unitOfWork.DidNotReceive().SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Returns_failure_for_invalid_status_transition()
    {
        // Arrange
        var order = CreatePendingOrder();
        var orderId = order.Id;

        _orderRepository
            .GetByIdAsync(orderId, Arg.Any<CancellationToken>())
            .Returns(order);

        // Pending -> Delivered is not a valid transition
        var command = new UpdateOrderStatusCommand(orderId, OrderStatus.Delivered);

        // Act
        var result = await _sut.Handle(command, CancellationToken.None);

        // Assert
        Assert.True(result.IsFailure);
        Assert.Equal(OrderErrors.InvalidStatusTransition, result.Error);
        await _unitOfWork.DidNotReceive().SaveChangesAsync(Arg.Any<CancellationToken>());
    }
}
