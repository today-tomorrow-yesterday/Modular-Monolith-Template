---
name: mm-conventions
description: Use when writing any code in this modular monolith - enforces naming conventions, ID patterns, and cross-module contract rules
---

# Modular Monolith Conventions

## Identity Rules

All entities use `Guid Id` with `Guid.CreateVersion7()` as their primary key. There is no separate internal vs external identity.

### Integration Events
- Identity property: `Guid {EntityName}Id` (e.g., `CustomerId`, `OrderId`, `ProductId`)

- Add `[EventDetailType("mt.{module}.{camelCaseEventName}")]` attribute
- Base: `IntegrationEvent(Id, OccurredOnUtc)` where `Id` = `Guid.CreateVersion7()`
- Remove events carry ONLY the `Guid {Entity}Id` — lean payload, nothing else

### API Response DTOs
- Use `Guid Id`
- Drop "Ref" prefix from properties (Ref is internal domain naming)

### Cache Entities in Consumer Modules
- Cross-module reference property: `Guid Ref{EntityName}Id` (e.g., `RefProductId`, `RefOrderId`)

- `Guid Id` uses `Guid.CreateVersion7()` with `ValueGeneratedNever()` in EF

## Entity Classification

| Pattern | Base Class | When to Use |
|---------|-----------|-------------|
| Source of truth (module owns this data) | `SoftDeletableEntity, IAggregateRoot` | Customer, Order, Product, Catalog |
| CDC cache with change detection | `Entity, ICacheProjection` | External data that emits domain events on changes |
| Read-only cache (no events) | `ICacheProjection` only | ProductCache, OrderCache |
| Cross-module cache with events | `Entity, ICacheProjection` | Cache that needs to detect changes (e.g., price revisions) |
| Child Entity | `Entity` | Owned by an aggregate (CustomerContact, OrderLine, ShippingAddress) |
| Value Object | `record` | Immutable, equality by value (CustomerName, Address, Email) |

## Property Naming

- `Id` — Guid v7, generated in `Create()` factory method (inherited from Entity base)
- `Ref{PropertyName}` — properties that reference external system data
- `Ref{EntityName}Id` — Guid referencing another module's entity Id (on cache entities, e.g., `RefProductId`)

- `LastSyncedAtUtc` — required on all `ICacheProjection` entities

## Domain Events

- Aggregate root events carry data needed by handlers (handlers load entity for full state)
- Remove events carry `Guid Id` (entity may be gone when handler runs)
- Add/Revise events carry no payload — handlers load the entity from the repository
- Event naming: `{Entity}{Action}DomainEvent` (e.g., `OrderPlacedDomainEvent`, `CustomerContactsChangedDomainEvent`)

## EF Configuration Patterns

- Column names: `snake_case` (e.g., `id`, `ref_home_center_number`)
- Index names: `ix_{table}_{column}` (e.g., `ix_customers_ref_product_id`)
- Cache tables: schema `cache`, table name `{entity}_cache`
- `Id`: Guid primary key with `ValueGeneratedNever()`

## Swagger / Minimal API

- Every endpoint MUST have `.WithName("UniqueOperationId")` for Swagger to distinguish them
- Without `.WithName()`, endpoints sharing `HandleAsync` get the same `operationId`

## Sensitive Data

- Mark financial fields with `[SensitiveData]`: prices, costs, invoice amounts, appraisals
- Mark PII with `[SensitiveData]`: addresses, phone numbers, names, SSN, DOB, serial numbers, loan numbers
- AES-256-GCM encryption via `[SensitiveData]` attribute — applied automatically by EF value converter
