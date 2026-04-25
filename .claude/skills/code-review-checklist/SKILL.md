---
name: mm-code-review
description: Use when reviewing code changes or PRs in this modular monolith - project-specific checklist covering ID leaks, naming conventions, cross-module boundaries, and common mistakes
---

# Modular Monolith Code Review Checklist

## Concept

This checklist covers mistakes specific to this template's architecture — things the compiler won't catch. General code quality (logic, readability, performance) is out of scope here. Use this alongside a standard code review; this checklist focuses on the patterns that are easy to get wrong in a modular monolith with CQRS, integration events, and cache projections.

## Sample Module Reference

> The sample modules are the canonical reference for what correct code looks like. Use them as ground truth when reviewing.

| Pattern | Where to Look |
|---------|---------------|
| Correct integration event shape | `src/Modules/SampleSales/IntegrationEvents/ProductCreatedIntegrationEvent.cs` |
| Correct ECST cache handler | `src/Modules/SampleOrders/Presentation/IntegrationEvents/ProductCreatedIntegrationEventHandler.cs` |
| Correct aggregate root pattern | `src/Modules/SampleOrders/Domain/Orders/Order.cs` |
| Correct EF configuration | `src/Modules/SampleOrders/Infrastructure/Persistence/Configurations/` |
| Correct endpoint pattern | `src/Modules/SampleOrders/Presentation/Endpoints/` |

---

## Critical: Cross-Module Boundary Violations

- [ ] **Integration events use `Guid {EntityName}Id`** — e.g., `CustomerId`, `OrderId`
- [ ] **API response DTOs use `Guid Id`**
- [ ] **No direct domain/application references between modules** — only IntegrationEvents project references
- [ ] **Integration events don't use "Ref" prefix** — that's internal domain naming
- [ ] **Remove events carry ONLY the Guid** — no extra fields beyond the identity

## Naming Conventions

- [ ] **Integration event identity:** `Guid {EntityName}Id` (e.g., `AccountId`, `OrderId`, `InvoiceId`)
- [ ] **Cache entity cross-ref:** `Guid Ref{EntityName}Id` (e.g., `RefProductId`, `RefOrderId`)
- [ ] **Event detail type:** `[EventDetailType("mt.{module}.{camelCaseEventName}")]`
- [ ] **EF columns:** snake_case (e.g., `ref_order_id`, `ref_customer_id`)
- [ ] **EF index names:** `ix_{table}_{column}` pattern
- [ ] **Error codes:** `{Entities}.{ErrorName}` (plural prefix)

## Entity Classification

- [ ] **Aggregate roots** use `SoftDeletableEntity, IAggregateRoot` — module owns the data
- [ ] **Simple cache** implements only `ICacheProjection` — no domain events needed
- [ ] **Cache with change detection** uses `Entity, ICacheProjection` — for caches that emit domain events
- [ ] **No `IAggregateRoot` on cache entities** — caches don't own the data

## Swagger / API

- [ ] **Every endpoint has `.WithName("UniqueOperationId")`** — Swagger breaks without it
- [ ] **Endpoints use `.WithTags()`** for grouping
- [ ] **Response wrapped in `ApiEnvelope<T>`**
- [ ] **Errors return ProblemDetails** via `ApiResponse.Problem`

## EF Core

- [ ] **JSONB uses `VersionedJsonConverter<T>`** — not `OwnsOne`/`ToJson`
- [ ] **Details classes implement `IVersionedDetails`** with `SchemaVersion` + `ExtensionData`
- [ ] **`[SensitiveData]` on financial and PII fields** — prices, addresses, SSN, DOB, serial numbers
- [ ] **No `.Ignore(DomainEvents)`** — EF skips `DomainEvents` automatically; adding Ignore causes errors
- [ ] **Correct PK strategy** — `Guid Id` with `ValueGeneratedNever()` for all entities

## Domain

- [ ] **Factory methods return entity** — no public constructors
- [ ] **Behavioral methods return `Result<T>`** — no exceptions for domain logic
- [ ] **`Id = Guid.CreateVersion7()`** in factory method
- [ ] **Domain events raised** in factory and behavioral methods
- [ ] **Collections exposed as `IReadOnlyCollection<T>`** via `.AsReadOnly()`

## Testing

- [ ] **Integration tests arrange via commands** — not direct DB inserts
- [ ] **Cache seeding uses `ICacheWriteScope.AllowWrites()`** in using block
- [ ] **Respawner includes correct schemas** — don't forget `"messaging"` for event tests
- [ ] **Event producer tests use SpyEventBus** + `Spy.Clear()` between phases
- [ ] **Event consumer tests reset both source and consumer databases**

## Common Mistakes We've Fixed

Real bugs caught in this codebase — check for these on every review:

1. **Missing curly braces on if/else** — even single-line returns need braces, no exceptions
2. **Handlers not sealed or not internal** — all command/query handlers must be `internal sealed`
3. **Missing `.WithName()` on endpoints** — causes Swagger to group unrelated endpoints
4. **`IAggregateRoot` on cache entities** — they don't own the data, should be `ICacheProjection`
5. **`Guid.NewGuid()` is banned** — every GUID in production code (entity IDs, event IDs, everything) must use `Guid.CreateVersion7()`. This is an architectural rule, not a preference. v4 GUIDs destroy database index locality at scale. Fail the review if any `Guid.NewGuid()` appears outside tests or migrations.
6. **`private set` on `LastSyncedAtUtc`** for `ICacheProjection` — interface requires public setter
7. **Cache writer interfaces in Presentation** — should live in Domain layer
8. **Cache handler missing `cacheWriteScope.AllowWrites()`** — writes are blocked without it
9. **`DateTime.UtcNow` in handlers** — use `dateTimeProvider.UtcNow` instead
10. **`.Ignore(DomainEvents)` in EF config** — EF skips it automatically; explicit Ignore breaks things
