using Modules.SampleOrders.Domain.Customers;
using Modules.SampleOrders.Domain.Orders;
using Modules.SampleOrders.Domain.Orders.Events;
using Modules.SampleOrders.Domain.ProductsCache;
using Modules.SampleOrders.IntegrationEvents;
using ModularTemplate.Application.EventBus;
using ModularTemplate.Application.Messaging;
using ModularTemplate.Domain;

namespace Modules.SampleOrders.Application.Orders.PlaceOrder;

internal sealed class OrderPlacedDomainEventHandler(
    IOrderRepository orderRepository,
    ICustomerRepository customerRepository,
    IProductCacheRepository productCacheRepository,
    IEventBus eventBus,
    IDateTimeProvider dateTimeProvider) : DomainEventHandler<OrderPlacedDomainEvent>
{
    public override async Task Handle(
        OrderPlacedDomainEvent domainEvent,
        CancellationToken cancellationToken = default)
    {
        var order = await orderRepository.GetByIdAsync(
            domainEvent.EntityId,
            cancellationToken);

        if (order is null)
        {
            return;
        }

        var customer = await customerRepository.GetByIdAsync(
            order.CustomerId,
            cancellationToken);

        var lines = new List<OrderLineDto>();

        foreach (var line in order.Lines)
        {
            var productId = Guid.Empty;

            if (line is ProductLine productLine && productLine.ProductCacheId.HasValue)
            {
                var cache = await productCacheRepository.GetByIdAsync(
                    productLine.ProductCacheId.Value,
                    cancellationToken);

                if (cache is not null)
                {
                    productId = cache.RefProductId;
                }
            }

            lines.Add(new OrderLineDto(
                productId,
                line.Quantity,
                line.UnitPrice.Amount,
                line.UnitPrice.Currency));
        }

        await eventBus.PublishAsync(
            new OrderPlacedIntegrationEvent(
                Guid.CreateVersion7(),
                dateTimeProvider.UtcNow,
                order.Id,
                customer?.Id ?? Guid.Empty,
                lines,
                order.TotalPrice.Amount,
                order.TotalPrice.Currency,
                order.Status.ToString(),
                order.OrderedAtUtc),
            cancellationToken);
    }
}
