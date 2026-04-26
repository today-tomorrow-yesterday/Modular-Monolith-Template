---
name: domain-modeling
description: Use when creating domain entities, value objects, aggregate roots, or domain events - covers entity patterns, Result types, domain errors, and factory methods
---

# Domain Modeling Patterns

## Concept

Entities in this template follow DDD aggregate patterns. Each aggregate root owns its data, controls mutations through factory and behavioral methods, raises domain events for side effects, and returns `Result`/`Result<T>` instead of throwing exceptions. Child entities are owned by the aggregate and never accessed directly from outside. Value objects are immutable records with factory methods.

## Sample Module Reference

> These files are complete working examples of every domain modeling pattern.

| Pattern | File |
|---------|------|
| Aggregate root (with children) | `src/Modules/SampleOrders/Domain/Orders/Order.cs` |
| Aggregate root (simpler) | `src/Modules/SampleSales/Domain/Products/Product.cs` |
| Child entity | `src/Modules/SampleOrders/Domain/Orders/OrderLine.cs` |
| Value object | `src/Modules/SampleOrders/Domain/Customers/CustomerName.cs` |
| Domain errors | `src/Modules/SampleOrders/Domain/Orders/OrderErrors.cs` |
| Domain events | `src/Modules/SampleOrders/Domain/Orders/Events/` |
| Repository interface | `src/Modules/SampleOrders/Domain/Orders/IOrderRepository.cs` |

---

## Entity Classification

| Type | Inherits | Implements | When |
|------|----------|------------|------|
| Aggregate Root | `SoftDeletableEntity` | `IAggregateRoot` | Module owns this data |
| CDC Cache with Events | `Entity` | `ICacheProjection` | External data with change detection |
| Simple Cache | — | `ICacheProjection` | External data, no events |
| Child Entity | `Entity` | — | Owned by an aggregate |
| Value Object | — | — | Immutable, equality by value |

---

## Aggregate Root Template

```csharp
public sealed class {Entity} : SoftDeletableEntity, IAggregateRoot
{
    private readonly List<{Child}> _{children} = [];

    private {Entity}() { }  // EF constructor

    public {Property} {Property} { get; private set; }
    // ... other properties with { get; private set; }

    public IReadOnlyCollection<{Child}> {Children} => _{children}.AsReadOnly();

    // ─── Factory Methods ───
    public static Result<{Entity}> Create(string name /* params */)
    {
        if (string.IsNullOrWhiteSpace(name))
        {
            return Result.Failure<{Entity}>({Entity}Errors.NameEmpty);
        }

        var entity = new {Entity}
        {
            Id = Guid.CreateVersion7(),
            {Property} = name,
        };
        entity.Raise(new {Entity}CreatedDomainEvent());
        return entity;
    }

    // ─── Behavioral Methods ───
    public Result Update(string name /* params */)
    {
        if (string.IsNullOrWhiteSpace(name))
        {
            return Result.Failure({Entity}Errors.NameEmpty);
        }

        {Property} = name;
        Raise(new {Entity}UpdatedDomainEvent());
        return Result.Success();
    }

    public Result Add{Child}(/* params */)
    {
        // business rule checks...
        var child = new {Child} { Id = Guid.CreateVersion7(), {EntityId} = Id /* ... */ };
        _{children}.Add(child);
        return Result.Success();
    }
}
```

**Inheritance chain:** `SoftDeletableEntity` → `AuditableEntity` → `Entity` → (Id, DomainEvents, Raise)

**Rules:**
- `sealed class` — no inheritance beyond the base chain
- Private parameterless constructor for EF
- Factory methods return `Result<{Entity}>` with validation (never `new {Entity}()` from outside)
- `Guid.CreateVersion7()` for Id
- `Raise()` domain events in factory methods and behavioral methods
- Return `Result`/`Result<T>` from all public methods, not exceptions
- Always use curly braces on if/else — even single-line returns
- Collections exposed as `IReadOnlyCollection<T>` via `.AsReadOnly()`

> Cross-module FK properties on aggregate roots use plain `{EntityName}Id` (e.g., `public Guid OrderId { get; private set; }`). Never use the `Ref` prefix on aggregate root properties — that prefix belongs on cache entities only.

**Factory method validation scope:** Factory methods validate the **intrinsic quality** of their parameters (non-empty string, positive decimal, non-default enum value). They do NOT validate FK existence — that belongs in the application handler after a cache or repository lookup returns null. Avoid returning errors that describe external-system state (e.g., `NotFound`, `OrderNotFound`) from a factory method; those are handler-level concerns.

---

## Child Entity Factory Methods

**Child entity factory methods** may return the entity directly (not `Result<T>`) when: (a) the parent aggregate's behavioral method already enforces the relevant business rule, or (b) FluentValidation enforces input constraints before the handler runs. If neither holds, return `Result<T>`. When omitting validation in a child factory, add a brief comment explaining which of these conditions applies.

---

## Value Object Template

```csharp
public sealed record {ValueObject}
{
    private {ValueObject}() { }

    public string Field1 { get; private init; } = string.Empty;
    public string? Field2 { get; private init; }

    public static {ValueObject} Create(string field1, string? field2 = null)
    {
        return new {ValueObject}
        {
            Field1 = field1,
            Field2 = field2
        };
    }
}
```

**Rules:**
- Use `record` for automatic equality
- Private constructor + static `Create()` factory
- `private init` setters (immutable after creation)

---

## Result Pattern

```csharp
// Success
return Result.Success();
return Result.Success(data);

// Failure
return Result.Failure({Entity}Errors.NotFound);
return Result.Failure<Guid>({Entity}Errors.NameEmpty);

// In handlers — check and propagate
var result = entity.DoSomething();
if (result.IsFailure)
{
    return result;
}
```

---

## Domain Errors Template

```csharp
public static class {Entity}Errors
{
    // Parameterized errors — static methods
    public static Error NotFound(Guid id) =>
        Error.NotFound("{Entities}.NotFound", $"The {entity} with Id '{id}' was not found.");

    // Fixed errors — static readonly fields
    public static readonly Error NameEmpty =
        Error.Validation("{Entities}.NameEmpty", "The {entity} name cannot be empty.");

    public static readonly Error InvalidStatusTransition =
        Error.Validation("{Entities}.InvalidStatusTransition", "Invalid status transition.");
}
```

Error codes: `{Entities}.{ErrorName}` (plural entity name prefix). Static methods for errors with parameters, static readonly fields for fixed errors.

---

## Domain Events Templates

```csharp
// Parameterless — handler loads entity from DB
public sealed record {Entity}CreatedDomainEvent : DomainEvent;

// With identity — entity may be gone when handler runs (e.g., for removal)
public sealed record {Entity}RemovedDomainEvent(Guid EntityId) : DomainEvent;

// With change data — when handler needs specific context without loading entity
public sealed record {Entity}StatusChangedDomainEvent(string NewStatus) : DomainEvent;
```

`EntityId` is set automatically by the `Raise()` infrastructure — don't set it manually in the record constructor.

---

## Repository Interface Template

```csharp
// Full write access (aggregate roots)
public interface I{Entity}Repository : IRepository<{Entity}, Guid>
{
    Task<{Entity}?> GetByIdAsync(Guid id, CancellationToken ct = default);
    // ... additional query methods
}

// Read-only (cache projections)
public interface I{Entity}CacheRepository : IReadRepository<{Entity}Cache, Guid>
{
    // ... query-only methods
}
```

---

## Command/Query Separation

**Commands** modify state, return `Result` or `Result<Guid>`:
```csharp
public sealed record Create{Entity}Command(string Name /* params */) : ICommand;
public sealed record Create{Entity}Command(string Name /* params */) : ICommand<Guid>;  // returns Id on create
public sealed record Update{Entity}Command(Guid Id, string Name /* params */) : ICommand;
```

**Queries** read state, return `Result<T>`:
```csharp
public sealed record Get{Entity}Query(Guid Id) : IQuery<{Entity}Response>;
public sealed record Get{Entities}Query(/* filter params */) : IQuery<IReadOnlyCollection<{Entity}Response>>;
```

---

## Validators (FluentValidation)

```csharp
internal sealed class {Command}Validator : AbstractValidator<{Command}>
{
    public {Command}Validator()
    {
        RuleFor(x => x.Name)
            .NotEmpty()
            .MaximumLength(200);

        RuleFor(x => x.Amount)
            .GreaterThan(0)
            .When(x => x.Amount.HasValue);
    }
}
```

---

## Checklist

- [ ] Aggregate roots: `sealed class`, `SoftDeletableEntity, IAggregateRoot`, private ctor, factory methods returning `Result<T>`
- [ ] `Guid.CreateVersion7()` for Id in factory methods
- [ ] Domain events raised in factory and behavioral methods
- [ ] Behavioral methods return `Result`/`Result<T>`, not exceptions
- [ ] Value objects use `record` with `Create()` factory and `private init` setters
- [ ] Collections exposed via `IReadOnlyCollection<T>` using `.AsReadOnly()`
- [ ] Error codes follow `{Entities}.{ErrorName}` pattern
- [ ] Curly braces on all if/else statements
