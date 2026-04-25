---
name: soft-delete
description: Use when implementing soft delete on an aggregate root - covers SoftDeletableEntity base class, EF global query filter, delete behavioral method, and query filter bypass
---

# Soft Delete

## Concept

Soft delete marks a record as deleted without physically removing it from the database. The aggregate root exposes a `Delete()` behavioral method that sets `IsDeleted = true` and raises a domain event. An EF Core global query filter automatically excludes deleted records from all queries. Use `IgnoreQueryFilters()` only for explicit restore or admin scenarios.

All aggregate roots in this template already extend `SoftDeletableEntity` — so soft delete infrastructure is always available. The only question is whether you expose a `Delete()` behavioral method on the entity.

## Sample Module Reference

> These files demonstrate `SoftDeletableEntity` in use. All four aggregate roots in the sample modules extend it.

| Entity | File |
|--------|------|
| `Order` (SampleOrders) | `src/Modules/SampleOrders/Domain/Orders/Order.cs` |
| `Customer` (SampleOrders) | `src/Modules/SampleOrders/Domain/Customers/Customer.cs` |
| `Product` (SampleSales) | `src/Modules/SampleSales/Domain/Products/Product.cs` |
| `Catalog` (SampleSales) | `src/Modules/SampleSales/Domain/Catalogs/Catalog.cs` |

---

## Rules

- All aggregate roots extend `SoftDeletableEntity, IAggregateRoot` — this is the base class, not an optional add-on
- `Delete()` and `Restore()` call `MarkDeleted()`/`MarkRestored()` from the base class — don't set `IsDeleted` directly
- EF config must include `HasQueryFilter(e => !e.IsDeleted)` — without it, deleted records appear in all queries
- Use `IgnoreQueryFilters()` ONLY for explicit admin/restore scenarios
- Raise domain events in both `Delete()` and `Restore()` so downstream handlers can react

---

## Templates

### Entity — Delete and Restore Methods

```csharp
public sealed class {Entity} : SoftDeletableEntity, IAggregateRoot
{
    // SoftDeletableEntity provides:
    //   bool IsDeleted { get; private set; }
    //   DateTime? DeletedAtUtc { get; private set; }

    public static Result<{Entity}> Create(/* params */) { ... }

    public Result Delete()
    {
        if (IsDeleted)
        {
            return Result.Failure({Entity}Errors.AlreadyDeleted);
        }

        MarkDeleted();   // sets IsDeleted = true, DeletedAtUtc = now
        Raise(new {Entity}DeletedDomainEvent());
        return Result.Success();
    }

    public Result Restore()
    {
        if (!IsDeleted)
        {
            return Result.Failure({Entity}Errors.NotDeleted);
        }

        MarkRestored();  // clears IsDeleted, DeletedAtUtc
        Raise(new {Entity}RestoredDomainEvent());
        return Result.Success();
    }
}
```

### EF Configuration — Soft Delete Properties

Call `ConfigureSoftDeleteProperties()` after `ConfigureAuditProperties()`. This single call handles column mapping for `is_deleted`, `deleted_at_utc`, `deleted_by_user_id`, the `HasQueryFilter`, and the `is_deleted` index.

```csharp
internal sealed class {Entity}Configuration : IEntityTypeConfiguration<{Entity}>
{
    public void Configure(EntityTypeBuilder<{Entity}> builder)
    {
        builder.ToTable("{table}", Schemas.{Module});

        builder.Property(e => e.Id).HasColumnName("id").ValueGeneratedNever();
        // ... other property mappings ...

        builder.ConfigureAuditProperties();
        builder.ConfigureSoftDeleteProperties(); // handles is_deleted, deleted_at_utc, query filter, and index
    }
}
```

> **Do NOT** manually add `builder.Property(e => e.IsDeleted)`, `builder.Property(e => e.DeletedAtUtc)`, or `builder.HasQueryFilter(e => !e.IsDeleted)` — `ConfigureSoftDeleteProperties()` does all of this. Adding them manually creates duplicate mappings that cause EF errors.

### Delete Command Handler

```csharp
internal sealed record Delete{Entity}Command(Guid {Entity}Id) : ICommand;

internal sealed class Delete{Entity}CommandHandler(
    I{Entity}Repository repository,
    IUnitOfWork unitOfWork) : ICommandHandler<Delete{Entity}Command>
{
    public async Task<Result> Handle(
        Delete{Entity}Command command,
        CancellationToken cancellationToken)
    {
        var entity = await repository.GetByIdAsync(command.{Entity}Id, cancellationToken);

        var result = entity.Delete();
        if (result.IsFailure)
        {
            return result;
        }

        await unitOfWork.SaveChangesAsync(cancellationToken);
        return Result.Success();
    }
}
```

### Bypassing the Filter (Admin/Restore Only)

```csharp
// Only use IgnoreQueryFilters() when the use case explicitly requires deleted records
var entity = await _dbContext.Set<{Entity}>()
    .IgnoreQueryFilters()
    .FirstOrDefaultAsync(e => e.Id == id, cancellationToken);
```

---

## Checklist

- [ ] Entity extends `SoftDeletableEntity, IAggregateRoot`
- [ ] `Delete()` calls `MarkDeleted()` — does NOT set `IsDeleted` directly
- [ ] `Restore()` calls `MarkRestored()` — does NOT clear `IsDeleted` directly
- [ ] EF config calls `builder.ConfigureSoftDeleteProperties()` — do NOT add manual `HasQueryFilter` or property mappings
- [ ] Domain events raised in both `Delete()` and `Restore()`
- [ ] `IgnoreQueryFilters()` used ONLY for explicit restore/admin scenarios
