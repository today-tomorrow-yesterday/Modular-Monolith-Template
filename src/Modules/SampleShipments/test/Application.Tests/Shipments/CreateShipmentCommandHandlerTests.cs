using Modules.SampleShipments.Application.Shipments.CreateShipment;
using Modules.SampleShipments.Domain;
using Modules.SampleShipments.Domain.OrderCache;
using Modules.SampleShipments.Domain.Shipments;
using ModularTemplate.Application.Persistence;
using NSubstitute;
using Xunit;

namespace Modules.SampleShipments.Application.Tests.Shipments;

public sealed class CreateShipmentCommandHandlerTests
{
    private readonly IOrderCacheRepository _orderCacheRepository = Substitute.For<IOrderCacheRepository>();
    private readonly IShipmentRepository _shipmentRepository = Substitute.For<IShipmentRepository>();
    private readonly IUnitOfWork<ISampleShipmentsModule> _unitOfWork = Substitute.For<IUnitOfWork<ISampleShipmentsModule>>();
    private readonly CreateShipmentCommandHandler _sut;

    private static readonly Guid OrderId = Guid.CreateVersion7();

    public CreateShipmentCommandHandlerTests()
    {
        _sut = new CreateShipmentCommandHandler(_orderCacheRepository, _shipmentRepository, _unitOfWork);
    }

    private static CreateShipmentCommand BuildCommand(Guid? orderId = null) =>
        new(
            orderId ?? OrderId,
            "UPS",
            "Ground",
            "John Doe",
            "123 Main St",
            null,
            "Springfield",
            "IL",
            "62701",
            "US",
            null);

    private static OrderCache BuildOrderCache() =>
        new()
        {
            RefOrderId = OrderId,
            CustomerId = Guid.CreateVersion7(),
            Status = "Pending",
            ShipToName = "John Doe",
            ShipToAddressLine1 = "123 Main St",
            ShipToCity = "Springfield",
            ShipToState = "IL",
            ShipToPostalCode = "62701",
            ShipToCountry = "US",
            OrderedAtUtc = DateTime.UtcNow,
            LastSyncedAtUtc = DateTime.UtcNow
        };

    [Fact]
    public async Task Returns_Id_when_order_exists_and_no_active_shipment()
    {
        _orderCacheRepository
            .GetByOrderIdAsync(OrderId, Arg.Any<CancellationToken>())
            .Returns(BuildOrderCache());

        _shipmentRepository
            .HasActiveShipmentForOrderAsync(OrderId, Arg.Any<CancellationToken>())
            .Returns(false);

        var result = await _sut.Handle(BuildCommand(), CancellationToken.None);

        Assert.True(result.IsSuccess);
        Assert.NotEqual(Guid.Empty, result.Value);
    }

    [Fact]
    public async Task Adds_shipment_to_repository_on_success()
    {
        _orderCacheRepository
            .GetByOrderIdAsync(OrderId, Arg.Any<CancellationToken>())
            .Returns(BuildOrderCache());

        _shipmentRepository
            .HasActiveShipmentForOrderAsync(OrderId, Arg.Any<CancellationToken>())
            .Returns(false);

        await _sut.Handle(BuildCommand(), CancellationToken.None);

        _shipmentRepository.Received(1).Add(Arg.Any<Shipment>());
    }

    [Fact]
    public async Task Returns_failure_when_order_not_in_cache()
    {
        _orderCacheRepository
            .GetByOrderIdAsync(OrderId, Arg.Any<CancellationToken>())
            .Returns((OrderCache?)null);

        var result = await _sut.Handle(BuildCommand(), CancellationToken.None);

        Assert.True(result.IsFailure);
        Assert.Equal(ShipmentErrors.OrderNotFound, result.Error);
    }

    [Fact]
    public async Task Returns_failure_when_active_shipment_exists()
    {
        _orderCacheRepository
            .GetByOrderIdAsync(OrderId, Arg.Any<CancellationToken>())
            .Returns(BuildOrderCache());

        _shipmentRepository
            .HasActiveShipmentForOrderAsync(OrderId, Arg.Any<CancellationToken>())
            .Returns(true);

        var result = await _sut.Handle(BuildCommand(), CancellationToken.None);

        Assert.True(result.IsFailure);
        Assert.Equal(ShipmentErrors.OrderAlreadyHasActiveShipment, result.Error);
    }

    [Fact]
    public async Task Calls_SaveChangesAsync_on_success()
    {
        _orderCacheRepository
            .GetByOrderIdAsync(OrderId, Arg.Any<CancellationToken>())
            .Returns(BuildOrderCache());

        _shipmentRepository
            .HasActiveShipmentForOrderAsync(OrderId, Arg.Any<CancellationToken>())
            .Returns(false);

        await _sut.Handle(BuildCommand(), CancellationToken.None);

        await _unitOfWork.Received(1).SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Does_not_call_SaveChangesAsync_when_order_not_found()
    {
        _orderCacheRepository
            .GetByOrderIdAsync(OrderId, Arg.Any<CancellationToken>())
            .Returns((OrderCache?)null);

        await _sut.Handle(BuildCommand(), CancellationToken.None);

        await _unitOfWork.DidNotReceive().SaveChangesAsync(Arg.Any<CancellationToken>());
    }
}
