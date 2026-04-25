---
name: error-handling
description: Use when implementing error handling - covers the full error flow from domain errors through Result types to ProblemDetails API responses
---

# Error Handling — Domain to API

## Concept

This template uses a layered error handling approach: domain errors → Result types → ProblemDetails responses. No exceptions for business logic. Each layer has a specific responsibility: domain entities define what can go wrong, command handlers propagate failures, FluentValidation catches invalid input before handlers run, and endpoints translate errors into HTTP responses. The `ApiResponse.Problem()` helper maps error types to HTTP status codes automatically.

## Sample Module Reference

> These files show the error handling layers working together in a complete example.

| Layer | File |
|-------|------|
| Domain errors | `src/Modules/SampleOrders/Domain/Orders/OrderErrors.cs` |
| Behavioral method returning Result | `src/Modules/SampleOrders/Domain/Orders/Order.cs` |
| Command handler checking Result | `src/Modules/SampleOrders/Application/Orders/CreateOrder/CreateOrderCommandHandler.cs` |
| Endpoint using Result.Match | `src/Modules/SampleOrders/Presentation/Endpoints/Orders/V1/CreateOrderEndpoint.cs` |
| FluentValidation validator | `src/Modules/SampleOrders/Application/Orders/CreateOrder/CreateOrderCommandValidator.cs` |

---

## Layer 1: Domain Errors

**File:** `src/Modules/{Module}/Domain/{Aggregate}/{Entity}Errors.cs`

```csharp
public static class {Entity}Errors
{
    // Parameterized errors — static methods
    public static Error NotFound(Guid id) =>
        Error.NotFound("{Entities}.NotFound", $"The {entity} with Id '{id}' was not found.");

    // Fixed errors — static readonly fields
    public static readonly Error CannotModify =
        Error.Validation("{Entities}.CannotModify", "This {entity} cannot be modified in its current state.");

    public static readonly Error InvalidStatusTransition =
        Error.Validation("{Entities}.InvalidStatusTransition", "Invalid status transition.");

    public static readonly Error AlreadyExists =
        Error.Conflict("{Entities}.AlreadyExists", "A {entity} with this identifier already exists.");
}
```

**Error types available:**
- `Error.NotFound(code, message)` — 404
- `Error.Validation(code, message)` — 400
- `Error.Conflict(code, message)` — 409
- `Error.Failure(code, message)` — 500

**Conventions:**
- Error codes: `{Entities}.{ErrorName}` (plural entity prefix)
- Use `static readonly` fields for fixed errors, `static` methods for parameterized errors (e.g., `NotFound(Guid id)`)
- Define errors next to the entity that owns the business rule

---

## Layer 2: Result Type

Domain entities and command handlers return `Result` or `Result<T>` — never throw exceptions for domain logic.

**In entities (behavioral methods):**
```csharp
public Result UpdateStatus({Entity}Status newStatus)
{
    if (!IsValidStatusTransition(Status, newStatus))
    {
        return Result.Failure({Entity}Errors.InvalidStatusTransition);
    }

    Status = newStatus;
    Raise(new {Entity}StatusChangedDomainEvent(newStatus));
    return Result.Success();
}
```

**In command handlers:**
```csharp
public async Task<Result<Guid>> Handle(Create{Entity}Command command, CancellationToken ct)
{
    var result = {Entity}.Create(command.Name, command.Description);
    if (result.IsFailure)
    {
        return Result.Failure<Guid>(result.Error);
    }

    repository.Add(result.Value);
    await unitOfWork.SaveChangesAsync(ct);
    return result.Value.Id;
}
```

**In query handlers:**
```csharp
public async Task<Result<{Entity}Response>> Handle(Get{Entity}Query query, CancellationToken ct)
{
    var entity = await repository.GetByIdAsync(query.{Entity}Id, ct);
    if (entity is null)
    {
        return Result.Failure<{Entity}Response>({Entity}Errors.NotFound(query.{Entity}Id));
    }

    return new {Entity}Response(entity.Id, entity.Name, ...);
}
```

---

## Layer 3: FluentValidation (Request Validation)

**File:** `src/Modules/{Module}/Application/{Feature}/{Command}/{Command}Validator.cs`

```csharp
internal sealed class Create{Entity}CommandValidator : AbstractValidator<Create{Entity}Command>
{
    public Create{Entity}CommandValidator()
    {
        RuleFor(x => x.Name).NotEmpty().MaximumLength(200);
        RuleFor(x => x.Amount).GreaterThan(0).When(x => x.Amount.HasValue);
        RuleFor(x => x.Email).EmailAddress().When(x => !string.IsNullOrEmpty(x.Email));
    }
}
```

Validators run automatically via the MediatR pipeline behavior. Failed validation returns `400 Bad Request` with ProblemDetails before the handler executes.

---

## Layer 4: API Response (ProblemDetails)

**Endpoint uses `Result.Match()` with `ApiResponse` helpers:**

```csharp
// In endpoint handler method:
var result = await sender.Send(command, cancellationToken);

return result.Match(
    id => ApiResponse.Created($"/{entities}/{id}", new Create{Entity}Response(id)),
    ApiResponse.Problem);    // Method group — converts Error → ProblemDetails
```

**`ApiResponse` static helpers:**
- `ApiResponse.Ok(data)` — 200 with `ApiEnvelope<T>` wrapper
- `ApiResponse.Created(location, data)` — 201 with Location header
- `ApiResponse.Success()` — 200 with null data
- `ApiResponse.Problem(error)` — Maps `Error` type to HTTP status code

**Error → HTTP status mapping:**
| Error Type | HTTP Status | Example |
|-----------|-------------|---------|
| `Error.NotFound` | 404 Not Found | Entity not found by Id |
| `Error.Validation` | 400 Bad Request | Business rule violation |
| `Error.Conflict` | 409 Conflict | Duplicate entity |
| `Error.Failure` | 500 Internal Server Error | Unexpected failure |

**`ApiEnvelope<T>` response shape:**
```json
{
  "data": { ... },
  "errors": null,
  "isSuccess": true
}
```

```json
{
  "data": null,
  "errors": [{ "code": "{Entities}.NotFound", "message": "The {entity} with Id '...' was not found." }],
  "isSuccess": false
}
```

---

## Layer 5: Global Exception Handler

**File:** `src/Common/Presentation/GlobalExceptionHandler.cs`

Catches unhandled exceptions (infrastructure failures, null refs, etc.) and converts to 500 ProblemDetails. This is the safety net — domain logic should never reach here.

---

## Rules

1. **Domain logic → `Result` type** — never throw exceptions
2. **Infrastructure failures → exceptions** — caught by global handler
3. **Request validation → FluentValidation** — runs before handler
4. **Domain validation → Error types** — runs inside handler/entity
5. **API response → `ApiResponse.Problem()`** — consistent ProblemDetails format
6. **Never catch and swallow** — let errors propagate to the appropriate layer

---

## Checklist

- [ ] Domain errors defined in `{Entity}Errors.cs` next to the entity
- [ ] Error codes follow `{Entities}.{ErrorName}` pattern (plural prefix)
- [ ] Static methods for parameterized errors (e.g., `NotFound(Guid id)`), static readonly fields for fixed errors
- [ ] Behavioral methods return `Result`/`Result<T>`, not exceptions
- [ ] Command handlers check `result.IsFailure` before proceeding
- [ ] Query handlers return `Result.Failure({Entity}Errors.NotFound(...))` for missing entities
- [ ] Endpoints use `result.Match(success, ApiResponse.Problem)`
- [ ] FluentValidation validator exists for each command with required fields
- [ ] No `try/catch` in domain or application layers
