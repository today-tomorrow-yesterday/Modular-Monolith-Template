# ADR-001: Result Pattern Over Exceptions for Domain Control Flow

## Status
Accepted

## Context

Domain operations can fail in two categories:

**Expected failures** — outcomes that are part of normal business logic:
- Entity not found by ID
- Business rule violation (e.g., order cannot be cancelled after shipment)
- Validation failure (e.g., name is empty)
- Conflict (e.g., duplicate entity)
- Permission denied

**Exceptional failures** — unexpected infrastructure or programming errors:
- Database connection lost
- Null reference from a programming mistake
- Memory exhaustion
- Unhandled third-party library error

The question: should expected failures use exceptions or explicit return types?

### Problems With Exception-Based Flow Control

```csharp
// Exception-based — the signature lies
public async Task<Order> GetOrderAsync(Guid id)
{
    var order = await _repo.GetByIdAsync(id);
    if (order is null)
    {
        throw new NotFoundException($"Order {id} not found.");  // control flow by exception
    }
    return order;
}

// Caller has to know to catch it
try
{
    var order = await GetOrderAsync(id);
    // ... success path
}
catch (NotFoundException ex)
{
    return NotFound(ex.Message);
}
```

Problems:
- Exceptions are 100–1000x more expensive than returning a value (stack trace capture)
- Method signatures do not communicate failure cases — callers discover them at runtime
- `catch` blocks at the endpoint layer become a second control flow mechanism
- Difficult to pattern match and compose

## Decision

Use the `Result` / `Result<T>` return type for all expected domain failures. Reserve exceptions for genuinely unexpected conditions.

### Result Type Contract

```csharp
// Success
Result.Success()
Result.Success(entity)          // implicit conversion also works: return entity;

// Failure
Result.Failure(SomeErrors.NotFound)
Result.Failure<Guid>(SomeErrors.NameEmpty)
```

### Domain Entity — Behavioral Methods

```csharp
public Result Cancel(string reason)
{
    if (Status == OrderStatus.Shipped)
    {
        return Result.Failure(OrderErrors.CannotCancelShippedOrder);
    }

    Status = OrderStatus.Cancelled;
    Raise(new OrderCancelledDomainEvent(reason));
    return Result.Success();
}
```

### Command Handler — Propagating Failures

```csharp
public async Task<Result> Handle(CancelOrderCommand command, CancellationToken ct)
{
    var order = await _orderRepository.GetByIdAsync(command.OrderId, ct);
    // Note: repository throws EntityNotFoundException if null.
    // ExceptionHandlingPipelineBehavior converts it to Result.Failure automatically.

    var result = order.Cancel(command.Reason);
    if (result.IsFailure)
    {
        return result;
    }

    await _unitOfWork.SaveChangesAsync(ct);
    return Result.Success();
}
```

### Endpoint — Translating to HTTP

```csharp
var result = await sender.Send(command, cancellationToken);

return result.Match(
    () => ApiResponse.Success(),
    ApiResponse.Problem);   // Error → ProblemDetails with correct HTTP status
```

### Error → HTTP Status Mapping

| Error Type | HTTP Status |
|-----------|-------------|
| `Error.NotFound` | 404 Not Found |
| `Error.Validation` | 400 Bad Request |
| `Error.Conflict` | 409 Conflict |
| `Error.Failure` | 500 Internal Server Error |

## What Still Uses Exceptions

- Infrastructure failures (DB disconnect, AWS API errors) — caught by `GlobalExceptionHandler`, returned as 500
- Programming errors (null ref, index out of range) — caught by `GlobalExceptionHandler`
- `EntityNotFoundException` thrown by repositories when `GetByIdAsync` returns null — caught by `ExceptionHandlingPipelineBehavior` and converted to `Result.Failure` automatically

The `GlobalExceptionHandler` is the safety net. Domain logic should never reach it for expected outcomes.

## Consequences

### Positive
- Method signatures are honest — callers see failure is possible
- `result.Match(success, ApiResponse.Problem)` is 3 lines vs. try/catch blocks throughout
- Pattern matching on `Result` composes cleanly
- 100–1000x cheaper than exception stack traces for expected paths
- Consistent HTTP response format via `ApiResponse.Problem()`

### Negative
- More verbose than throwing — handlers must check `result.IsFailure`
- New developers unfamiliar with Result pattern need onboarding
- Some boilerplate in propagating failures through layers

### Mitigations
- `ExceptionHandlingPipelineBehavior` handles the repository null case automatically — handlers do not null-check after `GetByIdAsync`
- `error-handling` skill documents every layer with examples
- `ApiResponse.Problem()` handles the HTTP mapping — endpoints stay 3 lines
