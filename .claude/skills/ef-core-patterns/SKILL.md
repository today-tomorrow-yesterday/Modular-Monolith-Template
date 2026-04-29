---
name: ef-core-patterns
description: Use when writing EF Core configurations, JSONB details classes, versioned converters, encryption, or generating migrations - covers all persistence patterns in this project
---

# EF Core Patterns

## Concept

Each module has its own `ModuleDbContext` extending `ModuleDbContext<T>`. Entity configurations live in `Infrastructure/Persistence/Configurations/`. The key rules: all PKs are `Guid` with `ValueGeneratedNever()` (application-assigned); JSONB columns use `VersionedJsonConverter<T>` (never `OwnsOne`/`ToJson`); value objects stored as flat columns use `OwnsOne`; `DomainEvents` is never explicitly ignored (EF skips it automatically).

## Sample Module Reference

> Read these files for complete working examples of every EF pattern in this template.

| Pattern | File |
|---------|------|
| Aggregate root configuration | `src/Modules/SampleOrders/Infrastructure/Persistence/Configurations/OrderConfiguration.cs` |
| Child entity relationship | `src/Modules/SampleOrders/Infrastructure/Persistence/Configurations/OrderLineConfiguration.cs` |
| Cache entity configuration | `src/Modules/SampleOrders/Infrastructure/Persistence/Configurations/ProductCacheConfiguration.cs` |
| Value object (`OwnsOne`) | `src/Modules/SampleSales/Infrastructure/Persistence/Configurations/ProductConfiguration.cs` |
| DbContext with schema | `src/Modules/SampleOrders/Infrastructure/Persistence/OrdersDbContext.cs` |

---

## Schema Routing

`ModuleDbContext` calls `modelBuilder.HasDefaultSchema(Schema)` where `Schema` is the module's primary schema constant (e.g., `"billing"`, `"inventory"`, `"accounts"` — whatever you define in `Schemas.cs`). Any entity configured **without** an explicit schema lands in the module's primary schema.

**Exception:** Inbox and outbox messages are hardcoded to `"messaging"` schema inside `OutboxMessageConfiguration` and `InboxMessageConfiguration`. `HasDefaultSchema` does NOT affect them. Every module's database always has a `messaging` schema for these tables.

---

## JSONB Details with Versioning

JSONB columns use `VersionedJsonConverter<T>` (NOT `OwnsOne`/`ToJson`) for forward-compatible schema evolution.

### Details Class

```csharp
using ModularTemplate.Domain.Entities;

namespace Modules.{Module}.Domain.{Feature};

public sealed class {Entity}Details : IVersionedDetails
{
    public int SchemaVersion { get; set; } = 1;

    [JsonExtensionData]
    public Dictionary<string, JsonElement>? ExtensionData { get; set; }

    // Domain-specific properties
    public string? Field1 { get; set; }
    public decimal? Amount { get; set; }
}
```

**Rules:**
- Always implement `IVersionedDetails` (from `ModularTemplate.Domain.Entities`)
- Always include `SchemaVersion` (default = current version)
- Always include `[JsonExtensionData] ExtensionData` (captures unknown fields during deserialization)
- Use `System.Text.Json` attributes (NOT Newtonsoft)

### EF Configuration for JSONB

```csharp
builder.Property(e => e.Details)
    .HasColumnName("details")
    .HasColumnType("jsonb")
    .HasConversion(new VersionedJsonConverter<{Entity}Details>());
```

### Version Upgrades

When the schema evolves, create an upgrader:

```csharp
public sealed class {Entity}DetailsV2Upgrader : IDetailsUpgrader<{Entity}Details>
{
    public int FromVersion => 1;
    public int ToVersion => 2;

    public {Entity}Details Upgrade({Entity}Details details)
    {
        // Transform v1 → v2
        details.SchemaVersion = 2;
        return details;
    }
}
```

Register in `DetailsVersionRegistry<T>`:
```csharp
var registry = new DetailsVersionRegistry<{Entity}Details>();
registry.Register(new {Entity}DetailsV2Upgrader());
// Pass to converter: new VersionedJsonConverter<{Entity}Details>(registry)
```

---

## Sensitive Data Encryption

Fields marked with `[SensitiveData]` are automatically encrypted at rest using AES-256-GCM. `ModuleDbContext.OnModelCreating` applies `EncryptionValueConverter` to every `[SensitiveData]` property automatically — **do NOT add `.HasConversion()` in EF configurations for these fields**.

> **Critical: Never use `HasMaxLength` on `[SensitiveData]` fields.**
> AES-256-GCM ciphertext is ~40–60 bytes longer than the plaintext. PostgreSQL enforces `character varying(N)` against the *stored* (encrypted) value, not the domain value. A field with `[SensitiveData]` and `HasMaxLength(2)` (e.g., a state abbreviation stored as "CA") will fail at runtime with `22001: value too long for type character varying(2)` because the ciphertext is ~44 bytes. Omit `HasMaxLength` for all encrypted fields — they become `text` columns.

```csharp
// Domain entity — mark fields here, EF picks it up automatically
[SensitiveData] public string ShipToState { get; private set; }    // "CA" plaintext → ~44 bytes ciphertext
[SensitiveData] public string? TaxId { get; private set; }
[SensitiveData] public decimal? TotalAmount { get; private set; }

// EF config — NO HasMaxLength for [SensitiveData] fields; column becomes 'text'
builder.Property(e => e.ShipToState)
    .HasColumnName("ship_to_state")
    .IsRequired();

builder.Property(e => e.TaxId)
    .HasColumnName("tax_id");
// HasMaxLength deliberately omitted: AES-256-GCM ciphertext is ~40-60 bytes longer
// than the plaintext value; column must accommodate the encrypted length.
```

**❌ WRONG — both of these cause runtime errors or silent double-encryption:**
```csharp
// WRONG: HasMaxLength based on plaintext length → 22001 at runtime
builder.Property(e => e.ShipToState).HasMaxLength(2);

// WRONG: SensitiveDataConverter applied twice (once by ModuleDbContext, once here)
builder.Property(e => e.Address).HasConversion(new SensitiveDataConverter()).HasMaxLength(300);
```

**Exception:** JSONB-typed fields that need versioned deserialization use `HasConversion(new VersionedJsonConverter<T>())` in EF config — that is a different converter for a different purpose.

**Requires:** `ENCRYPTION_KEY` environment variable (base64-encoded 32-byte key) at runtime and during migrations.

---

## EF Configuration Conventions

### Column Naming
All columns use `snake_case`:
```csharp
builder.Property(e => e.Ref{Entity}Id).HasColumnName("ref_{entity}_id");
builder.Property(e => e.LastSyncedAtUtc).HasColumnName("last_synced_at_utc");
builder.Property(e => e.CreatedAtUtc).HasColumnName("created_at_utc");
```

### Primary Keys

All entities use `Guid Id` with `Guid.CreateVersion7()`. Configure with `ValueGeneratedNever()` in EF:
```csharp
builder.Property(e => e.Id).HasColumnName("id").ValueGeneratedNever();
```

---

## Relationships (Child Entities)

```csharp
// Parent configuration — owns the collection
builder.HasMany(e => e.{Children})
    .WithOne()
    .HasForeignKey(c => c.{Parent}Id)
    .OnDelete(DeleteBehavior.Cascade);

// Child entity configuration
builder.ToTable("{child_table}", Schemas.{Module});  // use your module schema constant
builder.HasKey(c => c.Id);
builder.Property(c => c.Id).HasColumnName("id").ValueGeneratedNever();
builder.Property(c => c.{Parent}Id).HasColumnName("{parent}_id").IsRequired();
builder.HasIndex(c => new { c.{Parent}Id, c.{Field} }).IsUnique()
    .HasDatabaseName("ix_{child_table}_{parent_id}_{field}");
```

---

## Value Objects (OwnsOne)

`OwnsOne` IS correct for value objects stored as flat columns (NOT JSONB):

```csharp
builder.OwnsOne(e => e.{ValueObject}, vo =>
{
    vo.Property(v => v.Amount).HasColumnName("{field}").HasPrecision(18, 2).IsRequired();
    vo.Property(v => v.Currency).HasColumnName("{field}_currency").HasMaxLength(3).IsRequired();
});
```

**Never** use `OwnsOne`/`ToJson` for JSONB — use `VersionedJsonConverter<T>` instead.

---

## Repository Include Pattern

Always `.Include()` navigation properties that callers need:

```csharp
public override async Task<{Entity}?> GetByIdAsync(Guid id, CancellationToken ct = default)
{
    return await DbSet
        .Include(e => e.{Children})
        .Include(e => e.{OtherNavigation})
        .FirstOrDefaultAsync(e => e.Id == id, ct);
}
```

Missing `.Include()` = child collections silently return empty.

---

## Index Naming

All indexes: `ix_{table}_{column}` pattern:
```csharp
builder.HasIndex(e => e.{Field})
    .HasDatabaseName("ix_{table}_{field}");

// Composite:
builder.HasIndex(e => new { e.{Field1}, e.{Field2} })
    .HasDatabaseName("ix_{table}_{field1}_{field2}");
```

---

## Checklist

- [ ] `Guid Id` with `ValueGeneratedNever()` on all entities (including cache entities)
- [ ] `HasMany`/`WithOne`/`HasForeignKey` for child entity relationships
- [ ] Child table uses `Schemas.{Module}` constant — not the string literal
- [ ] `OwnsOne` for flat value objects, `VersionedJsonConverter<T>` for JSONB
- [ ] Index names follow `ix_{table}_{column}` pattern
- [ ] `.Include()` in repository for navigation properties
- [ ] `snake_case` column names via `.HasColumnName()`
- [ ] No `.Ignore(DomainEvents)` — EF skips it automatically; explicit Ignore causes errors
- [ ] `[SensitiveData]` on financial and PII fields
- [ ] No `HasMaxLength` on any `[SensitiveData]` field — ciphertext is ~40–60 bytes longer than plaintext; any length constraint applies to the stored encrypted value and will cause `22001` at runtime
