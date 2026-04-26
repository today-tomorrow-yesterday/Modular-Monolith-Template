# Common Anti-patterns

> Mistakes Claude tends to generate in .NET code. Every one of these has been seen in practice. Check for them before committing.

---

## 1. `Guid.NewGuid()` Instead of `Guid.CreateVersion7()`

```csharp
// Wrong — random GUID, bad for database index performance
Id = Guid.NewGuid()

// Correct — time-ordered UUID v7, sequential inserts
Id = Guid.CreateVersion7()
```

`Guid.CreateVersion7()` generates time-ordered UUIDs. Sequential inserts into the primary key index are dramatically faster than random inserts. This is enforced everywhere in this template.

---

## 2. `async void` Methods

```csharp
// Wrong — exceptions are swallowed, cannot be awaited
public async void ProcessOrderAsync() { ... }

// Correct
public async Task ProcessOrderAsync() { ... }
```

`async void` exceptions disappear silently and crash the process in unpredictable ways. Only valid use is event handlers (e.g., UI button clicks). Never in ASP.NET Core or domain code.

---

## 3. `.Result` / `.Wait()` on Tasks (Sync-over-Async)

```csharp
// Wrong — blocks the thread, risks deadlock in ASP.NET
var order = repository.GetByIdAsync(id).Result;
repository.GetByIdAsync(id).Wait();

// Correct
var order = await repository.GetByIdAsync(id);
```

ASP.NET Core uses a SynchronizationContext. Blocking on a Task with `.Result` or `.Wait()` can deadlock when the awaited continuation tries to resume on the same blocked thread.

---

## 4. `new HttpClient()` Direct Construction

```csharp
// Wrong — socket exhaustion, DNS staleness
var client = new HttpClient();
var response = await client.GetAsync(url);

// Correct — use typed client registered via IHttpClientFactory
internal sealed class PaymentClient(HttpClient httpClient) : IPaymentClient { ... }
// Registered: services.AddHttpClient<IPaymentClient, PaymentClient>()
```

Each `new HttpClient()` holds a socket. Disposing it does not immediately release the socket. Under load, you exhaust the socket pool. Use `IHttpClientFactory` — see the `httpclient-factory` skill.

---

## 5. `DateTime.Now` / `DateTime.UtcNow` Directly

```csharp
// Wrong — not testable, timezone-sensitive
var createdAt = DateTime.Now;
var expiresAt = DateTime.UtcNow.AddHours(1);

// Correct — inject TimeProvider
internal sealed class CreateOrderCommandHandler(TimeProvider timeProvider) ...
var createdAt = timeProvider.GetUtcNow();
```

`DateTime.Now` hardcodes the system clock, making time-dependent logic impossible to test. `TimeProvider` (built into .NET 8+) is injectable and has `FakeTimeProvider` for tests.

---

## 6. Throwing Exceptions for Expected Domain Failures

```csharp
// Wrong — exception for a predictable business outcome
public Order GetById(Guid id)
{
    var order = _context.Orders.Find(id);
    if (order is null) throw new NotFoundException($"Order {id} not found.");
    return order;
}

// Correct — Result type
public async Task<Result<Order>> GetByIdAsync(Guid id, CancellationToken ct)
{
    var order = await _context.Orders.FindAsync([id], ct);
    if (order is null) return Result.Failure<Order>(OrderErrors.NotFound(id));
    return order;
}
```

Exceptions are 100–1000x more expensive than returning a value (stack trace capture). "Not found" is not exceptional — it is an expected business outcome. See `adr-result-over-exceptions.md`.

Note: this template's repositories throw `EntityNotFoundException` which `ExceptionHandlingPipelineBehavior` converts to `Result.Failure` automatically — handlers don't need null checks after `GetByIdAsync`.

---

## 7. Catching `System.Exception` Broadly

```csharp
// Wrong — hides bugs, swallows critical errors
try { await DoSomethingAsync(); }
catch (Exception ex) { _logger.LogError(ex, "Something failed"); }

// Correct — let the GlobalExceptionHandler catch unexpected errors
// Only catch what you can handle
try { await DoSomethingAsync(); }
catch (OperationCanceledException) { /* expected on shutdown */ }
```

Broad `catch (Exception)` hides programming errors and infrastructure failures. The `GlobalExceptionHandler` middleware catches unhandled exceptions and returns a sanitized 500. Trust it — don't swallow at each callsite.

---

## 8. Service Locator Pattern

```csharp
// Wrong — hidden dependency, untestable
public class OrderService(IServiceProvider sp)
{
    public async Task DoSomething()
    {
        var repo = sp.GetRequiredService<IOrderRepository>();
    }
}

// Correct — explicit constructor injection
public class OrderService(IOrderRepository orderRepository) { ... }
```

Resolving from `IServiceProvider` inside a class hides dependencies. Every dependency should be declared in the constructor (primary constructor in this template). `IServiceProvider` is acceptable only in factory methods and middleware.

---

## 9. String Interpolation in Log Messages

```csharp
// Wrong — breaks structured logging, allocates even when log level is off
_logger.LogInformation($"Order {orderId} created for customer {customerId}");

// Correct — structured template with named properties
_logger.LogInformation("Order {OrderId} created for customer {CustomerId}", orderId, customerId);
```

String interpolation evaluates immediately, even if the log level is not active. Structured templates with named properties create queryable log data in CloudWatch and are only evaluated if the message will actually be written.

---

## 10. EF Core Without `AsNoTracking()` on Read Queries

```csharp
// Wrong — change tracker overhead on read-only data
var orders = await _context.Orders
    .Where(o => o.CustomerId == customerId)
    .ToListAsync(ct);

// Correct
var orders = await _context.Orders
    .AsNoTracking()
    .Where(o => o.CustomerId == customerId)
    .Select(o => new OrderResponse(o.Id, o.Description, o.Status.ToString()))
    .ToListAsync(ct);
```

Change tracking adds memory and CPU overhead for each loaded entity. Never enable it for read-only queries. Better: project directly to DTOs with `.Select()` — never load full entities for reads.

---

## 11. Registering Scoped Services in Singletons

```csharp
// Wrong — scoped service captured in singleton lifetime
services.AddSingleton<ICacheWarmer>(sp =>
    new CacheWarmer(sp.GetRequiredService<IOrderRepository>())); // scoped!

// Correct — inject IServiceScopeFactory and create a scope when needed
services.AddSingleton<ICacheWarmer>(sp =>
{
    var scopeFactory = sp.GetRequiredService<IServiceScopeFactory>();
    return new CacheWarmer(scopeFactory);
});
```

A scoped service (e.g., `DbContext`, `IOrderRepository`) captured in a singleton retains stale state across requests. Use `IServiceScopeFactory` to create a short-lived scope when a singleton needs scoped services.

---

## 12. Missing `CancellationToken` Propagation

```csharp
// Wrong — client disconnects are not respected
public async Task<List<Order>> GetOrdersAsync()
{
    return await _context.Orders.ToListAsync(); // no cancellation token
}

// Correct — propagate CancellationToken through the entire call chain
public async Task<List<Order>> GetOrdersAsync(CancellationToken ct = default)
{
    return await _context.Orders.ToListAsync(ct);
}
```

Without `CancellationToken`, database and HTTP calls continue processing after the client disconnects, consuming resources unnecessarily. Every async method that calls I/O must accept and propagate a `CancellationToken`. MediatR passes it automatically to handlers.

---

## 13. Missing `.Include()` for Navigation Properties

```csharp
// Wrong — navigation collection will be empty
var order = await _context.Orders
    .FirstOrDefaultAsync(o => o.Id == id, ct);
// order.Lines is empty — EF does not lazy load

// Correct
var order = await _context.Orders
    .Include(o => o.Lines)
    .FirstOrDefaultAsync(o => o.Id == id, ct);
```

This template disables lazy loading. Navigation properties are only populated when explicitly included with `.Include()`. Always include child collections needed by the handler. This is called out in CLAUDE.md.

---

## 14. Public Constructors on Domain Entities

```csharp
// Wrong — allows creating invalid entities
public class Order : SoftDeletableEntity, IAggregateRoot
{
    public Order(Guid customerId, string description)
    {
        // no validation, no domain event
    }
}

// Correct — private constructor + static factory returning Result<T>
public sealed class Order : SoftDeletableEntity, IAggregateRoot
{
    private Order() { }  // EF constructor

    public static Result<Order> Create(Guid customerId, string description)
    {
        if (string.IsNullOrWhiteSpace(description))
            return Result.Failure<Order>(OrderErrors.DescriptionEmpty);

        var order = new Order { Id = Guid.CreateVersion7(), CustomerId = customerId, Description = description };
        order.Raise(new OrderCreatedDomainEvent());
        return order;
    }
}
```

Public constructors bypass validation and skip domain events. Every entity uses a `private` constructor for EF and a `static Result<T> Create(...)` factory for all code.

---

## 15. `new List<T>()` Instead of `[]`

```csharp
// Wrong — old-style initialization
private readonly List<OrderLine> _lines = new List<OrderLine>();
var names = new List<string> { "Alice", "Bob" };
return Array.Empty<string>();

// Correct — collection expression
private readonly List<OrderLine> _lines = [];
var names = new List<string> { "Alice", "Bob" }; // actually: ["Alice", "Bob"]
return [];
```

Collection expressions are the C# 12+ standard. Shorter, works across all collection types, supports spread (`[..a, ..b]`).
