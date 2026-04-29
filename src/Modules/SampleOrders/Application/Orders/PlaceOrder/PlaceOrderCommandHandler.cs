using Modules.SampleOrders.Domain;
using Modules.SampleOrders.Domain.Customers;
using Modules.SampleOrders.Domain.Orders;
using Modules.SampleOrders.Domain.ProductsCache;
using ModularTemplate.Application.Messaging;
using ModularTemplate.Application.Persistence;
using ModularTemplate.Domain;
using ModularTemplate.Domain.Results;
using ModularTemplate.Domain.ValueObjects;

namespace Modules.SampleOrders.Application.Orders.PlaceOrder;

internal sealed class PlaceOrderCommandHandler(
    IOrderRepository orderRepository,
    ICustomerRepository customerRepository,
    IProductCacheRepository productCacheRepository,
    IUnitOfWork<ISampleOrdersModule> unitOfWork,
    IDateTimeProvider dateTimeProvider)
    : ICommandHandler<PlaceOrderCommand, Guid>
{
    public async Task<Result<Guid>> Handle(
        PlaceOrderCommand request,
        CancellationToken cancellationToken)
    {
        // Verify customer exists
        var customer = await customerRepository.GetByIdAsync(
            request.CustomerId,
            cancellationToken);

        if (customer is null)
        {
            return Result.Failure<Guid>(CustomerErrors.NotFound(request.CustomerId));
        }

        // Get product from local cache (synced from Sales module)
        var product = await productCacheRepository.GetByIdAsync(
            request.ProductCacheId,
            cancellationToken);

        if (product is null || !product.IsActive)
        {
            return Result.Failure<Guid>(OrderErrors.ProductNotFound);
        }

        var orderResult = Order.Place(customer.Id, dateTimeProvider.UtcNow);

        if (orderResult.IsFailure)
        {
            return Result.Failure<Guid>(orderResult.Error);
        }

        var order = orderResult.Value;

        // Create Money from product price
        var unitPriceResult = Money.Create(product.Price);
        if (unitPriceResult.IsFailure)
        {
            return Result.Failure<Guid>(unitPriceResult.Error);
        }

        var details = new ProductLineDetails
        {
            ProductName = product.Name
        };

        var addLineResult = order.AddProductLine(
            request.Quantity,
            unitPriceResult.Value,
            request.ProductCacheId,
            details);

        if (addLineResult.IsFailure)
        {
            return Result.Failure<Guid>(addLineResult.Error);
        }

        orderRepository.Add(order);

        await unitOfWork.SaveChangesAsync(cancellationToken);

        return order.Id;
    }
}
