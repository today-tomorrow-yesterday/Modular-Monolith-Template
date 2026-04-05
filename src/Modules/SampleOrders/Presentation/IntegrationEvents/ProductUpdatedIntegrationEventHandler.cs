using Microsoft.Extensions.Logging;
using Modules.SampleOrders.Domain.ProductsCache;
using Modules.SampleSales.IntegrationEvents;
using ModularTemplate.Application.Caching;
using ModularTemplate.Application.EventBus;
using ModularTemplate.Domain;

namespace Modules.SampleOrders.Presentation.IntegrationEvents;

internal sealed class ProductUpdatedIntegrationEventHandler(
    ICacheWriteScope cacheWriteScope,
    IProductCacheWriter productCacheWriter,
    IDateTimeProvider dateTimeProvider,
    ILogger<ProductUpdatedIntegrationEventHandler> logger)
    : IntegrationEventHandler<ProductUpdatedIntegrationEvent>
{
    public override async Task HandleAsync(
        ProductUpdatedIntegrationEvent integrationEvent,
        CancellationToken cancellationToken = default)
    {
        using var _ = cacheWriteScope.AllowWrites();

        logger.LogInformation(
            "Processing ProductUpdated: ProductId={ProductId}, Name={Name}, IsActive={IsActive}",
            integrationEvent.ProductId,
            integrationEvent.Name,
            integrationEvent.IsActive);

        var productCache = new ProductCache
        {
            RefProductId = integrationEvent.ProductId,
            Name = integrationEvent.Name,
            Description = integrationEvent.Description,
            Price = integrationEvent.Price,
            IsActive = integrationEvent.IsActive,
            LastSyncedAtUtc = dateTimeProvider.UtcNow
        };

        await productCacheWriter.UpsertAsync(productCache, cancellationToken);
    }
}
