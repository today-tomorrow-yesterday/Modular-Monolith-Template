---
name: scaffold-cross-module-cache
description: Use when adding a new cache projection that receives data from another module via integration events - creates cache entity, EF config, writer interface, repository, and event handler
---

# Cross-Module Cache Projection

## Concept

When module A needs data from module B, it never calls module B directly. Instead, module B publishes an ECST integration event carrying the full entity state, and module A stores a local read copy in a cache table. This cache table (`ICacheProjection`) is updated by an integration event handler every time the source module publishes a change. All queries in module A read from this local copy — no cross-module HTTP calls, no foreign keys across module boundaries.

Use this pattern when:
- You need to filter, sort, or join against another module's data in a query
- You need a local FK reference to an entity owned by another module

## Sample Module Reference

> These files exist in the template's sample modules. Read them as complete working examples. When you build your own domain and delete the sample modules, use the templates below instead.

| What | File |
|------|------|
| `ProductCache` entity (simple `ICacheProjection`) | `src/Modules/SampleOrders/Domain/ProductsCache/ProductCache.cs` |
| `IProductCacheWriter` interface | `src/Modules/SampleOrders/Domain/ProductsCache/IProductCacheWriter.cs` |
| `ProductCacheConfiguration` (EF) | `src/Modules/SampleOrders/Infrastructure/Persistence/Configurations/ProductCacheConfiguration.cs` |
| `ProductCacheRepository` (upsert) | `src/Modules/SampleOrders/Infrastructure/Persistence/Repositories/ProductCacheRepository.cs` |
| `ProductCreatedIntegrationEventHandler` | `src/Modules/SampleOrders/Presentation/IntegrationEvents/ProductCreatedIntegrationEventHandler.cs` |
| `OrderCache` entity (SampleSales caches SampleOrders) | `src/Modules/SampleSales/Domain/OrdersCache/OrderCache.cs` |

---

## Rules

- Cache entity cross-module reference: `Guid Ref{SourceEntity}Id` — e.g., `RefProductId`, `RefOrderId`
- Additional cross-module references on the same cache: `Guid Ref{OtherEntity}Id` — e.g., `RefCustomerId` on OrderCache
- **Every cache entity extends `Entity, ICacheProjection`** — all entities in this codebase extend the base `Entity` class. `Entity` provides the auto-assigned `Guid Id` property initializer. `ICacheProjection` adds `LastSyncedAtUtc`.
- `LastSyncedAtUtc` MUST have a **public setter** — the `ICacheProjection` interface requires it
- Writer interface lives in **Domain** layer. Implementation lives in **Infrastructure**.
- Integration event handler injects `ICacheWriteScope` + `I{SourceEntity}CacheWriter` directly — NOT `ISender`
- Always call `cacheWriteScope.AllowWrites()` before writing — cache writes are blocked by default
- Use `dateTimeProvider.UtcNow` for `LastSyncedAtUtc`, never `DateTime.UtcNow`

---

## Templates

### 1. Cache Entity

**File:** `src/Modules/{TargetModule}/Domain/{Feature}Cache/{SourceEntity}Cache.cs`

Every cache entity extends `Entity, ICacheProjection`. `Entity` provides the auto-assigned `Guid Id` — do NOT declare a separate `Id` property. `ICacheProjection` adds `LastSyncedAtUtc` with a public setter.

```csharp
using ModularTemplate.Domain.Caching;
using ModularTemplate.Domain.Entities;

namespace Modules.{TargetModule}.Domain.{Feature}Cache;

public sealed class {SourceEntity}Cache : Entity, ICacheProjection
{
    public Guid Ref{SourceEntity}Id { get; set; }    // source entity's Id — upsert key
    public string Field1 { get; set; } = string.Empty;
    public decimal Field2 { get; set; }
    // Mark financial/PII fields with [SensitiveData]
    public DateTime LastSyncedAtUtc { get; set; }    // public setter required by ICacheProjection
}
```

**If the cache also needs to raise domain events on change detection:**
```csharp
public sealed class {SourceEntity}Cache : Entity, ICacheProjection
{
    public Guid Ref{SourceEntity}Id { get; set; }
    public string Field1 { get; set; } = string.Empty;
    public DateTime LastSyncedAtUtc { get; set; }

    public void ApplyChangesFrom({SourceEntity}Cache incoming)
    {
        var significantChange = Field1 != incoming.Field1;
        Field1 = incoming.Field1;
        LastSyncedAtUtc = incoming.LastSyncedAtUtc;

        if (significantChange)
        {
            Raise(new {SourceEntity}CacheChangedDomainEvent());
        }
    }
}
```

---

### 2. Writer Interface

**File:** `src/Modules/{TargetModule}/Domain/{Feature}Cache/I{SourceEntity}CacheWriter.cs`
```csharp
namespace Modules.{TargetModule}.Domain.{Feature}Cache;

public interface I{SourceEntity}CacheWriter
{
    Task UpsertAsync({SourceEntity}Cache cache, CancellationToken cancellationToken = default);
}
```

---

### 3. EF Configuration

**File:** `src/Modules/{TargetModule}/Infrastructure/Persistence/Configurations/{SourceEntity}CacheConfiguration.cs`

```csharp
internal sealed class {SourceEntity}CacheConfiguration : IEntityTypeConfiguration<{SourceEntity}Cache>
{
    public void Configure(EntityTypeBuilder<{SourceEntity}Cache> builder)
    {
        builder.ToTable("{source_entity}_cache", Schemas.Cache);

        builder.HasKey(e => e.Id);
        builder.Property(e => e.Id).HasColumnName("id").ValueGeneratedNever();

        builder.Property(e => e.Ref{SourceEntity}Id)
            .HasColumnName("ref_{source_entity}_id")
            .IsRequired();

        builder.Property(e => e.Field1).HasColumnName("field1").IsRequired();
        builder.Property(e => e.Field2).HasColumnName("field2").IsRequired();

        builder.Property(e => e.LastSyncedAtUtc)
            .HasColumnName("last_synced_at_utc").IsRequired();

        builder.HasIndex(e => e.Ref{SourceEntity}Id).IsUnique()
            .HasDatabaseName("ix_{source_entity}_cache_ref_{source_entity}_id");
    }
}
```

---

### 4. Repository Implementation

**File:** `src/Modules/{TargetModule}/Infrastructure/Persistence/Repositories/{SourceEntity}CacheRepository.cs`

```csharp
internal sealed class {SourceEntity}CacheRepository({TargetModule}DbContext dbContext)
    : CacheReadRepository<{SourceEntity}Cache, Guid, {TargetModule}DbContext>(dbContext),
      I{SourceEntity}CacheRepository,
      I{SourceEntity}CacheWriter
{
    public async Task UpsertAsync({SourceEntity}Cache cache, CancellationToken cancellationToken = default)
    {
        var existing = await DbSet
            .FirstOrDefaultAsync(e => e.Ref{SourceEntity}Id == cache.Ref{SourceEntity}Id, cancellationToken);

        if (existing is null)
        {
            DbSet.Add(cache);
        }
        else
        {
            existing.Field1 = cache.Field1;
            existing.Field2 = cache.Field2;
            // ... update all cached fields
            existing.LastSyncedAtUtc = cache.LastSyncedAtUtc;
        }

        await DbContext.SaveChangesAsync(cancellationToken);
    }
}
```

---

### 5. Integration Event Handler

**File:** `src/Modules/{TargetModule}/Presentation/IntegrationEvents/{SourceModule}/{SourceEntity}{Action}IntegrationEventHandler.cs`

```csharp
internal sealed class {SourceEntity}{Action}IntegrationEventHandler(
    ICacheWriteScope cacheWriteScope,
    I{SourceEntity}CacheWriter cacheWriter,
    IDateTimeProvider dateTimeProvider,
    ILogger<{SourceEntity}{Action}IntegrationEventHandler> logger)
    : IntegrationEventHandler<{SourceEntity}{Action}IntegrationEvent>
{
    public override async Task HandleAsync(
        {SourceEntity}{Action}IntegrationEvent integrationEvent,
        CancellationToken cancellationToken = default)
    {
        using var _ = cacheWriteScope.AllowWrites();  // required — cache writes blocked by default

        logger.LogInformation(
            "Processing {SourceEntity}{Action}: {SourceEntity}Id={Id}",
            integrationEvent.{SourceEntity}Id);

        var cache = new {SourceEntity}Cache
        {
            Ref{SourceEntity}Id = integrationEvent.{SourceEntity}Id,
            Field1 = integrationEvent.Field1,         // map event fields → cache fields
            Field2 = integrationEvent.Field2,
            LastSyncedAtUtc = dateTimeProvider.UtcNow // always use dateTimeProvider, not DateTime.UtcNow
        };

        await cacheWriter.UpsertAsync(cache, cancellationToken);
    }
}
```

---

### 6. Wire Up

- Add `DbSet<{SourceEntity}Cache>` to `{TargetModule}DbContext`
- Add configuration to `OnModelCreating`
- Register `I{SourceEntity}CacheWriter` → `{SourceEntity}CacheRepository` in `{TargetModule}Module`
- Register `I{SourceEntity}CacheRepository` → `{SourceEntity}CacheRepository` for reads
- Generate migration

---

## Checklist

- [ ] **All fields from the spec's "What to cache" list are present** on the cache entity, mapped in EF config, and populated in the event handler — check each one explicitly. If an event does not carry a field listed in the spec's "What to cache", check whether a different event from the same source module carries it (e.g., an update event in addition to the create event). If no published event covers the field, document the gap explicitly with a TODO comment — do NOT silently cache empty/default values for structural fields, as this creates misleading records and masks a real spec gap.
- [ ] **ALL** cross-module ID references on the cache entity — both the primary upsert key and any secondary module-foreign IDs — use `Ref{EntityName}Id` (e.g., `RefOrderId`, `RefCustomerId`). The `Ref` prefix applies to every cross-module GUID stored on a cache entity, not just the primary lookup key.
- [ ] Cache entity extends `Entity, ICacheProjection` — do NOT declare a separate `Id` property (`Entity` provides it with auto-assign)
- [ ] `ValueGeneratedNever()` on `Id` in EF config — Entity base assigns Id in C#, not the database
- [ ] Table in `Schemas.Cache` schema, named `{source_entity}_cache`
- [ ] `LastSyncedAtUtc` has **public setter** — interface requires it
- [ ] Upsert matches on `Ref{SourceEntity}Id`, not on `Id`
- [ ] Integration event handler injects `ICacheWriteScope` + `I{SourceEntity}CacheWriter` + `IDateTimeProvider`
- [ ] Handler calls `cacheWriteScope.AllowWrites()` before writing
- [ ] Handler uses `dateTimeProvider.UtcNow` for `LastSyncedAtUtc`
- [ ] Writer interface in Domain layer, implementation in Infrastructure
- [ ] Registered in DbContext, module DI, migration generated
