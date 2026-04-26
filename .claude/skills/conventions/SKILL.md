---
name: mm-conventions
description: Use when writing any code in this modular monolith - enforces naming conventions, ID patterns, and cross-module contract rules
---

# Modular Monolith Conventions

## Concept

This template enforces strict naming and identity conventions across all module boundaries. Consistent naming prevents cross-module data leaks, ensures Swagger generates unique operation IDs, and makes integration event contracts unambiguous. The key rules: `Guid.CreateVersion7()` for all entity IDs, `Ref{EntityName}Id` prefix for cache cross-module references (never on events or DTOs), and `{Entities}.{ErrorName}` error codes.

## Sample Module Reference

> These files demonstrate the naming conventions in practice. The sample modules are scaffolding — delete them when building your own domain.

| Pattern | File |
|---------|------|
| Aggregate root Id pattern | `src/Modules/SampleOrders/Domain/Orders/Order.cs` |
| Cache entity `Ref{Entity}Id` | `src/Modules/SampleOrders/Domain/ProductsCache/ProductCache.cs` |
| Integration event identity (`{Entity}Id`) | `src/Modules/SampleSales/IntegrationEvents/ProductCreatedIntegrationEvent.cs` |
| Domain error codes | `src/Modules/SampleOrders/Domain/Orders/OrderErrors.cs` |
| API response DTO (`Guid Id`) | `src/Modules/SampleOrders/Application/Orders/GetOrder/OrderResponse.cs` |

---

## Identity Rules

All entities use `Guid Id` with `Guid.CreateVersion7()` as their primary key. There is no separate internal vs external identity.

> **`Guid.NewGuid()` is BANNED in this codebase.** Every Guid created in production code — entity IDs, event IDs, correlation IDs — must use `Guid.CreateVersion7()`. This is not a preference; it is an architectural rule. Version 7 GUIDs are time-sortable and enable efficient database indexing. `Guid.NewGuid()` (v4) is random and destroys index locality at scale. The verification pipeline checks for this and will fail if any `Guid.NewGuid()` is found outside of tests or migrations.

### Integration Events
- Identity property: `Guid {EntityName}Id` (e.g., `CustomerId`, `OrderId`, `ProductId`)
- Add `[EventDetailType("mt.{module}.{camelCaseEventName}")]` attribute
- Base: `IntegrationEvent(Id, OccurredOnUtc)` where `Id` = `Guid.CreateVersion7()`
- Remove events carry ONLY the `Guid {Entity}Id` — lean payload, nothing else

### API Response DTOs
- Use `Guid Id`
- Drop "Ref" prefix from properties (Ref is internal domain naming only)

### Cache Entities in Consumer Modules
- Cross-module reference property: `Guid Ref{EntityName}Id` (e.g., `RefProductId`, `RefOrderId`)
- `Guid Id` uses `Guid.CreateVersion7()` with `ValueGeneratedNever()` in EF

> **`Ref{EntityName}Id` is for cache entities ONLY.** Cross-module FK properties on aggregate roots use plain `{EntityName}Id` (e.g., `OrderId`, `CustomerId`). The `Ref` prefix signals a cross-module cache projection — aggregate roots do not receive this prefix.

---

## Entity Classification

| Pattern | Base Class | When to Use |
|---------|-----------|-------------|
| Source of truth (module owns this data) | `SoftDeletableEntity, IAggregateRoot` | Aggregate roots: Order, Invoice, Account |
| CDC cache with change detection | `Entity, ICacheProjection` | External data that emits domain events on changes |
| Read-only cache (no events) | `ICacheProjection` only | Cross-module read copies: ProductCache, OrderCache |
| Child Entity | `Entity` | Owned by an aggregate: OrderLine, ContactInfo |
| Value Object | `record` | Immutable, equality by value: CustomerName, Address |

---

## Property Naming

- `Id` — Guid v7, generated in `Create()` factory method (inherited from Entity base)
- `Ref{EntityName}Id` — Guid referencing another module's entity Id (on cache entities ONLY, e.g., `RefProductId`)
- `LastSyncedAtUtc` — required on all `ICacheProjection` entities (public setter required by interface)

---

## Domain Events

- Add/create events carry no payload — handlers load entity from repository
- Remove events carry `Guid Id` (entity may be gone when handler runs)
- State-change events carry the new state when handlers need context without loading the entity
- Event naming: `{Entity}{Action}DomainEvent` (e.g., `OrderPlacedDomainEvent`, `ProductUpdatedDomainEvent`)

---

## EF Configuration Patterns

- Column names: `snake_case` (e.g., `id`, `ref_product_id`, `last_synced_at_utc`)
- Index names: `ix_{table}_{column}` (e.g., `ix_product_cache_ref_product_id`)
- Cache tables: schema `cache`, table name `{entity}_cache`
- `Id`: Guid primary key with `ValueGeneratedNever()`

---

## Swagger / Minimal API

- Every endpoint MUST have `.WithName("UniqueOperationId")` for Swagger to distinguish them
- Without `.WithName()`, endpoints sharing `HandleAsync` get the same `operationId`
- Naming convention: `Get{Entity}ById`, `GetAll{Entities}`, `Create{Entity}`, `Update{Entity}`, `Delete{Entity}`

---

## Sensitive Data

- Mark financial fields with `[SensitiveData]`: prices, costs, amounts, appraisals
- Mark PII with `[SensitiveData]`: addresses, phone numbers, names, SSN, DOB, serial numbers
- AES-256-GCM encryption via `[SensitiveData]` attribute — applied automatically by EF value converter

---

## Checklist

- [ ] All entity IDs use `Guid.CreateVersion7()` — never `Guid.NewGuid()`
- [ ] Integration event identity: `Guid {EntityName}Id` (no Ref prefix on events)
- [ ] Cache entity cross-module reference: `Guid Ref{EntityName}Id`
- [ ] API response DTOs use `Guid Id` (no Ref prefix on responses)
- [ ] Domain event naming: `{Entity}{Action}DomainEvent`
- [ ] Error codes follow `{Entities}.{ErrorName}` pattern
- [ ] EF columns in `snake_case`
- [ ] Every endpoint has `.WithName("UniqueOperationId")`
- [ ] `LastSyncedAtUtc` has public setter on `ICacheProjection` entities
