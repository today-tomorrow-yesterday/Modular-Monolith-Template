---
name: caching
description: Use when adding caching to query handlers or invalidating cache on mutations — covers ICacheService usage, key conventions, and invalidation patterns
---

# Caching

## Concept

The template provides `ICacheService` — a Redis-backed abstraction wrapping `IDistributedCache`. Inject it in query handlers for expensive reads and call `RemoveAsync` in command handlers after mutations. Cache reads, never writes.

## Sample Module Reference

| Layer | File |
|-------|------|
| Cache service interface | `src/Common/Application/Caching/ICacheService.cs` |
| Cache service implementation | `src/Common/Infrastructure/Caching/CacheService.cs` |
| Cache options config | `src/Common/Infrastructure/Caching/CachingOptions.cs` |

---

## ICacheService Interface

```csharp
public interface ICacheService
{
    Task<T?> GetAsync<T>(string key, CancellationToken cancellationToken = default);

    Task SetAsync<T>(
        string key,
        T value,
        TimeSpan? expiration = null,
        CancellationToken cancellationToken = default);

    Task RemoveAsync(string key, CancellationToken cancellationToken = default);
}
```

---

## Cache Key Conventions

Define static cache keys next to the entity they cache. Keys follow `{module}:{entity}:{identifier}`.

```csharp
// In the query handler file, or a dedicated CacheKeys class per entity
internal static class OrderCacheKeys
{
    public static string ById(Guid id) => $"orders:order:{id}";
    public static string ByCustomer(Guid customerId) => $"orders:customer:{customerId}:orders";
}
```

---

## Query Handler — Cache-Aside Pattern

```csharp
internal sealed class GetOrderQueryHandler(
    IOrderRepository orderRepository,
    ICacheService cacheService) : IQueryHandler<GetOrderQuery, OrderResponse>
{
    public async Task<Result<OrderResponse>> Handle(GetOrderQuery query, CancellationToken ct)
    {
        var cacheKey = OrderCacheKeys.ById(query.OrderId);

        // 1. Try cache first
        var cached = await cacheService.GetAsync<OrderResponse>(cacheKey, ct);
        if (cached is not null)
        {
            return cached;
        }

        // 2. Load from database
        var order = await orderRepository.GetByIdAsync(query.OrderId, ct);
        if (order is null)
        {
            return Result.Failure<OrderResponse>(OrderErrors.NotFound(query.OrderId));
        }

        var response = new OrderResponse(order.Id, order.Description, order.Status.ToString(), order.CreatedAt);

        // 3. Populate cache — null expiration uses CachingOptions.DefaultExpirationMinutes
        await cacheService.SetAsync(cacheKey, response, cancellationToken: ct);

        return response;
    }
}
```

---

## Command Handler — Cache Invalidation

Invalidate after successful mutation, before or after `SaveChangesAsync`.

```csharp
internal sealed class UpdateOrderCommandHandler(
    IOrderRepository orderRepository,
    IUnitOfWork unitOfWork,
    ICacheService cacheService) : ICommandHandler<UpdateOrderCommand>
{
    public async Task<Result> Handle(UpdateOrderCommand command, CancellationToken ct)
    {
        var order = await orderRepository.GetByIdAsync(command.OrderId, ct);
        if (order is null)
        {
            return Result.Failure(OrderErrors.NotFound(command.OrderId));
        }

        var result = order.Update(command.Description);
        if (result.IsFailure)
        {
            return result;
        }

        await unitOfWork.SaveChangesAsync(ct);

        // Invalidate after successful save
        await cacheService.RemoveAsync(OrderCacheKeys.ById(command.OrderId), ct);

        return Result.Success();
    }
}
```

---

## Custom Expiration

Pass a `TimeSpan` to override the default (configured in `CachingOptions:DefaultExpirationMinutes`).

```csharp
// Cache for 5 minutes
await cacheService.SetAsync(cacheKey, response, expiration: TimeSpan.FromMinutes(5), cancellationToken: ct);

// Cache for 1 hour
await cacheService.SetAsync(cacheKey, response, expiration: TimeSpan.FromHours(1), cancellationToken: ct);
```

---

## Configuration (appsettings.json)

```json
{
  "Caching": {
    "DefaultExpirationMinutes": 10
  },
  "ConnectionStrings": {
    "Cache": "your-redis-connection-string"
  }
}
```

---

## Rules

1. **Cache reads, not writes** — `GetAsync`/`SetAsync` only in query handlers
2. **Invalidate in command handlers** — call `RemoveAsync` after `SaveChangesAsync` succeeds
3. **Static key methods** — define in a `{Entity}CacheKeys` class next to the entity
4. **Key format** — `{module}:{entity}:{identifier}` (all lowercase, colon-separated)
5. **Never cache user-specific data without isolating the key** — include user ID or tenant in the key when data is scoped
6. **No cache in domain layer** — caching belongs in Application (query handlers) only

---

## Checklist

- [ ] `ICacheService` injected via primary constructor in query handler
- [ ] Cache key follows `{module}:{entity}:{id}` convention
- [ ] Cache keys defined as `static` methods in a dedicated `CacheKeys` class
- [ ] `GetAsync` called first — returns early if hit
- [ ] `SetAsync` called after loading from repository
- [ ] `RemoveAsync` called in matching command handler after `SaveChangesAsync`
- [ ] Custom `TimeSpan` passed when the default expiry is wrong for this data
