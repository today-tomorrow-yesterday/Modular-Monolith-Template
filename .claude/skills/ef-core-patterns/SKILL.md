---
name: ef-core-patterns
description: Use when writing EF Core configurations, JSONB details classes, versioned converters, encryption, or generating migrations - covers all persistence patterns in this project
---

# EF Core Patterns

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
    public string? SomeField { get; set; }
    public decimal? SomeAmount { get; set; }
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

## Sensitive Data Encryption

Fields marked with `[SensitiveData]` are automatically encrypted at rest using AES-256-GCM via EF value converters.

```csharp
// Domain entity
[SensitiveData] public string? SerialNumber { get; private set; }
[SensitiveData] public decimal? TotalInvoiceAmount { get; private set; }

// For JSONB fields, use JsonEncryptionValueConverter in the EF config
```

**Requires:** `ENCRYPTION_KEY` environment variable (base64-encoded 32-byte key) at runtime and during migrations.

## EF Configuration Conventions

### Column Naming
All columns use `snake_case`:
```csharp
builder.Property(e => e.RefHomeCenterNumber).HasColumnName("ref_home_center_number");
builder.Property(e => e.LastSyncedAtUtc).HasColumnName("last_synced_at_utc");
```

### Primary Keys

**All entities** (source-of-truth and cache):
All entities use `Guid Id` with `Guid.CreateVersion7()`. Configure with `ValueGeneratedNever()` in EF:
```csharp
builder.Property(e => e.Id).HasColumnName("id").ValueGeneratedNever();
```

## Relationships (Child Entities)

```csharp
// Parent configuration — owns the collection
builder.HasMany(c => c.Products)
    .WithOne()
    .HasForeignKey(cp => cp.CatalogId)
    .OnDelete(DeleteBehavior.Cascade);

// Child entity configuration
builder.ToTable("catalog_products", Schemas.Sample);
builder.HasKey(cp => cp.Id);
builder.Property(cp => cp.Id).HasColumnName("id").ValueGeneratedNever();
builder.Property(cp => cp.CatalogId).HasColumnName("catalog_id").IsRequired();
builder.Property(cp => cp.ProductId).HasColumnName("product_id").IsRequired();
builder.HasIndex(cp => new { cp.CatalogId, cp.ProductId }).IsUnique()
    .HasDatabaseName("ix_catalog_products_catalog_id_product_id");
builder.HasIndex(cp => cp.ProductId)
    .HasDatabaseName("ix_catalog_products_product_id");
```

## Value Objects (OwnsOne)

`OwnsOne` IS correct for value objects stored as flat columns (NOT JSONB):

```csharp
builder.OwnsOne(p => p.Price, priceBuilder =>
{
    priceBuilder.Property(m => m.Amount).HasColumnName("price").HasPrecision(18, 2).IsRequired();
    priceBuilder.Property(m => m.Currency).HasColumnName("currency").HasMaxLength(3).IsRequired();
});
```

**Never** use `OwnsOne`/`ToJson` for JSONB — use `VersionedJsonConverter<T>` instead.

## Repository Include Pattern

Always `.Include()` navigation properties that callers need:

```csharp
public override async Task<Order?> GetByIdAsync(Guid id, CancellationToken ct = default)
{
    return await DbSet
        .Include(o => o.Lines)
        .Include(o => o.ShippingAddress)
        .FirstOrDefaultAsync(o => o.Id == id, ct);
}
```

Missing `.Include()` = child collections silently return empty.

## Index Naming

All indexes: `ix_{table}_{column}` pattern. Examples:
- `ix_orders_customer_id`
- `ix_catalog_products_catalog_id_product_id` (composite)

## Checklist

- [ ] `Guid Id` with `ValueGeneratedNever()` on all entities
- [ ] `HasMany`/`WithOne`/`HasForeignKey` for child entity relationships
- [ ] `OwnsOne` for flat value objects, `VersionedJsonConverter<T>` for JSONB
- [ ] Index names follow `ix_{table}_{column}` pattern
- [ ] `.Include()` in repository for navigation properties
- [ ] `snake_case` column names via `.HasColumnName()`
- [ ] No `.Ignore(DomainEvents)` — EF skips it automatically

