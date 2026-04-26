---
name: modern-csharp
description: Use when writing or reviewing C# code — enforces C# 14 / .NET 10 idioms used throughout this template (primary constructors, collection expressions, records, field keyword, pattern matching, and more)
---

# Modern C# Patterns (C# 14 / .NET 10)

## Core Principles

1. **Use the newest stable features** — C# 14 is the target. Language-level constructs over library workarounds.
2. **Immutability by default** — `record`, `readonly`, `init`, and `required` make illegal states unrepresentable.
3. **Value types where appropriate** — `readonly record struct` and `Span<T>` reduce GC pressure for hot paths.
4. **Readability over cleverness** — deeply nested patterns are worse than sequential checks.

---

## Primary Constructors

All handlers, repositories, and services use primary constructors. Never write manual field assignments.

```csharp
// Correct
internal sealed class CreateOrderCommandHandler(
    IOrderRepository orderRepository,
    IUnitOfWork unitOfWork) : ICommandHandler<CreateOrderCommand, Guid>
{
    public async Task<Result<Guid>> Handle(CreateOrderCommand command, CancellationToken ct)
    {
        // orderRepository and unitOfWork available directly — no _field declarations
    }
}

// Wrong — verbose field pattern
internal sealed class CreateOrderCommandHandler : ICommandHandler<CreateOrderCommand, Guid>
{
    private readonly IOrderRepository _orderRepository;
    public CreateOrderCommandHandler(IOrderRepository orderRepository) =>
        _orderRepository = orderRepository;
}
```

---

## Collection Expressions

Use `[]` for all empty and literal collections. Never `new List<T>()`, `Array.Empty<T>()`, or `new T[] {}`.

```csharp
// Correct
private readonly List<OrderLine> _lines = [];
return Result.Success(new PermissionsResponse(Guid.Empty, []));
string[] names = ["Alice", "Bob", "Carol"];
int[] merged = [..first, ..second, 99];    // spread operator

// Wrong
private readonly List<OrderLine> _lines = new List<OrderLine>();
return Array.Empty<string>();
```

---

## Records for Immutable Types

Commands, queries, domain events, and response DTOs all use `sealed record`.

```csharp
// Commands and queries
public sealed record CreateOrderCommand(Guid CustomerId, string Description) : ICommand<Guid>;
public sealed record GetOrderQuery(Guid OrderId) : IQuery<OrderResponse>;

// Domain events
public sealed record OrderCreatedDomainEvent : DomainEvent;
public sealed record OrderStatusChangedDomainEvent(string NewStatus) : DomainEvent;

// Response DTOs
public sealed record OrderResponse(Guid Id, string Description, string Status, DateTime CreatedAt);
```

### readonly record struct — For Small Value Objects

Use `readonly record struct` (stack-allocated, zero heap allocation) for small value types with 2–3 fields. Use `sealed record` (heap) for larger or reference-semantic value objects.

```csharp
// Small, frequently created — use readonly record struct
public readonly record struct Money(decimal Amount, string Currency)
{
    public static Money Zero(string currency) => new(0m, currency);
    public Money Add(Money other) => this with { Amount = Amount + other.Amount };
}

// Larger or needs factory validation — use sealed record with private constructor
public sealed record CustomerName
{
    private CustomerName() { }
    public string First { get; private init; } = string.Empty;
    public string Last { get; private init; } = string.Empty;

    public static CustomerName Create(string first, string last) =>
        new() { First = first, Last = last };
}
```

---

## The `field` Keyword (C# 14)

Access the auto-generated backing field in property accessors without declaring it manually. Use in domain entities when a property needs validation on set.

```csharp
// Validation in entity properties — no manual backing field needed
public sealed class Product : SoftDeletableEntity, IAggregateRoot
{
    public string Name
    {
        get => field;
        private set => field = string.IsNullOrWhiteSpace(value)
            ? throw new ArgumentException("Name cannot be empty.")
            : value.Trim();
    }

    public decimal Price
    {
        get => field;
        private set => field = value >= 0
            ? value
            : throw new ArgumentOutOfRangeException(nameof(value), "Price cannot be negative.");
    }
}
```

Note: entities in this template primarily use factory methods + `Result` for validation. Use `field` for properties that need lightweight self-protection independent of the Result flow.

---

## Pattern Matching

### Switch Expressions for Type Mapping

```csharp
// Map error type to HTTP status
private static int ToStatusCode(Error error) => error.Type switch
{
    ErrorType.NotFound   => StatusCodes.Status404NotFound,
    ErrorType.Validation => StatusCodes.Status400BadRequest,
    ErrorType.Conflict   => StatusCodes.Status409Conflict,
    _                    => StatusCodes.Status500InternalServerError
};
```

### Property Patterns on Result

```csharp
// Deconstruct Result without calling .IsSuccess and .Value separately
if (result is { IsSuccess: true, Value: var order })
{
    // order is typed and non-null here
}

// In switch expression
return result switch
{
    { IsSuccess: false } => ApiResponse.Problem(result.Error),
    { Value: var order } => ApiResponse.Ok(new OrderResponse(order.Id, order.Description))
};
```

### List Patterns

```csharp
// Match on collection shape
return items switch
{
    []           => "Empty",
    [var single] => $"One item: {single}",
    [var first, .., var last] => $"From {first} to {last}",
    _            => $"{items.Count} items"
};
```

### Null Checks

```csharp
// Correct — is null / is not null
if (order is null) { return Result.Failure<OrderResponse>(OrderErrors.NotFound(id)); }
if (entity is not null) { /* ... */ }

// Wrong
if (order == null) { }
if (entity != null) { }
```

### Don't Over-Pattern-Match

```csharp
// Bad — deeply nested property pattern
if (order is { Customer: { Address: { Country: { Code: "US" } } } }) { }

// Good — sequential checks
if (order.Customer.Address.Country.Code == "US") { }
```

---

## `required` Members

Use `required` on config and options classes to enforce initialization. The Options pattern with `ValidateOnStart()` catches missing values at startup.

```csharp
public sealed class PaymentOptions
{
    public const string SectionName = "Payment";

    public required string BaseUrl { get; init; }
    public required string ApiKey { get; init; }
    public int TimeoutSeconds { get; init; } = 30;
}
```

---

## `Guid.CreateVersion7()` — Always

Never `Guid.NewGuid()`. UUIDv7 is time-ordered, making database index inserts dramatically more efficient.

```csharp
// Correct — everywhere, always
Id = Guid.CreateVersion7()

// Wrong — never use this
Id = Guid.NewGuid()
```

---

## Sealed Classes

All implementations that won't be subclassed are `sealed`.

```csharp
internal sealed class CreateOrderCommandHandler : ICommandHandler<CreateOrderCommand, Guid> { }
public sealed class Order : SoftDeletableEntity, IAggregateRoot { }
internal sealed class OrderRepository : IOrderRepository { }
```

---

## Raw String Literals

Use `"""..."""` for multi-line SQL, JSON, or regex — no escape characters needed.

```csharp
var sql = """
    SELECT o.id, o.description, o.status
    FROM orders.orders o
    WHERE o.id = @OrderId
      AND o.deleted_at IS NULL
    """;

// Interpolated raw string — use $$ and {{}} for interpolation
var json = $$"""{"orderId": "{{orderId}}", "status": "{{status}}"}""";
```

---

## Span\<T\> for Zero-Allocation Slicing

Use `Span<T>` or `ReadOnlySpan<T>` when slicing strings or byte arrays in hot paths (e.g., parsing, serialization).

```csharp
// Parse without string allocation
ReadOnlySpan<char> input = "ORDER-12345".AsSpan();
int.TryParse(input[6..], out var orderId);

// Byte slicing in serialization (CacheService pattern)
ReadOnlySpan<byte> slice = buffer.WrittenSpan;
```

---

## Logging — Structured Templates Only

Always use message templates for logging. Never string interpolation inside log calls.

```csharp
// Correct — structured, queryable
logger.LogInformation("Order {OrderId} created for customer {CustomerId}", orderId, customerId);

// Wrong — breaks structured logging, allocates even when log level is disabled
logger.LogInformation($"Order {orderId} created for customer {customerId}");
```

---

## Decision Guide

| Scenario | Use |
|----------|-----|
| API request/response DTO | `sealed record` |
| Small value object (2–3 fields, no factory logic) | `readonly record struct` |
| Value object with factory validation | `sealed record` with `private` constructor + `static Create()` |
| Command / query | `sealed record` |
| Domain event | `sealed record : DomainEvent` |
| Handler / repository / service | `internal sealed class` with primary constructor |
| Config / options class | `sealed class` with `required` + `init` |
| Collection literal or initialization | `[]` |
| Multi-line SQL or JSON | Raw string literal `"""` |
| Property with inline validation | `field` keyword |
| Error type → HTTP status mapping | Switch expression |
| Checking Result success + extracting value | Property pattern `is { IsSuccess: true, Value: var x }` |
| New entity ID | `Guid.CreateVersion7()` — never `Guid.NewGuid()` |

---

## Anti-patterns Reference

| Wrong | Correct |
|-------|---------|
| `Guid.NewGuid()` | `Guid.CreateVersion7()` |
| `new List<T>()` | `[]` |
| `Array.Empty<T>()` | `[]` |
| Manual `_field` + constructor assignment | Primary constructor |
| `record` on large mutable objects | `sealed class` |
| `new T() { Prop = x }` when factory exists | `T.Create(x)` |
| `DateTime.Now` | Inject `TimeProvider` |
| `== null` / `!= null` | `is null` / `is not null` |
| `$"Order {id} ..."` in logger call | `"Order {OrderId} ..."` with args |

---

## Checklist

- [ ] Handlers use primary constructors (no `_field` declarations)
- [ ] Collections initialized with `[]` — no `new List<T>()` or `Array.Empty<T>()`
- [ ] Commands/queries/events are `sealed record`
- [ ] Implementations are `internal sealed class`
- [ ] All new Guids use `Guid.CreateVersion7()` — zero `Guid.NewGuid()`
- [ ] Config options use `required` + `init` for mandatory fields
- [ ] Logging uses structured templates, not string interpolation
- [ ] `is null` / `is not null` for null checks
- [ ] Switch expressions for type/status mapping
- [ ] `readonly record struct` for small value types (Money, coordinates, etc.)
- [ ] Raw string literals for multi-line SQL/JSON
