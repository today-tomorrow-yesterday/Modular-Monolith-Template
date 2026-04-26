# SampleShipments Skills Audit — Gap Log

**Module:** SampleShipments
**Audit phase:** Phase 3 — Validation and Gap Analysis
**Date:** 2026-04-25
**Spec:** `docs/AI template tuning/SampleShipments-phase1-spec.md`

---

## Verification Pipeline Results

| Phase | Result | Notes |
|-------|--------|-------|
| `dotnet build` | PASS | 0 errors, 0 warnings |
| Domain unit tests | PASS | 19 tests |
| Application unit tests | PASS | 6 tests |
| Architecture tests | PASS | (run as part of full suite) |
| Integration tests | NOT RUN | Require live PostgreSQL — fail at DB connection. Not a code defect. |
| Event flow tests | NOT RUN | Same reason as above — infrastructure dependency |

**Convention checks:**

| Check | Result | Notes |
|-------|--------|-------|
| No `Guid.NewGuid()` in production code | PASS | No instances found outside tests/migrations |
| No braceless `if` statements | PASS | All if-blocks use curly braces |
| No `.Ignore(DomainEvents)` in EF configs | PASS | Not present anywhere |
| No `DateTime.UtcNow` in handlers/domain | PASS | Two comment-lines in handlers reference it as what NOT to do; `dateTimeProvider.UtcNow` used throughout |
| `[DisallowConcurrentExecution]` on all 3 jobs | PASS | Present on ProcessOutboxJob, ProcessInboxJob, ProcessSqsJob |
| All endpoints have `.WithName()` | PASS | All 6 endpoints have unique operation IDs |
| `[SensitiveData]` on PII/address fields | PASS | All ship-to address and name fields on `Shipment` and `OrderCache` are marked |

---

## Gaps Found

### GAP-001 — `Shipment` aggregate uses `RefOrderId` instead of `OrderId`

| Field | Value |
|-------|-------|
| **Type** | Ambiguous guidance |
| **Severity** | MEDIUM |
| **Skill** | `conventions` / `domain-modeling` |

**What happened:** The `Shipment` aggregate root (`Shipment.cs` line 14) uses `public Guid RefOrderId` to store the cross-module reference to the SampleOrders module. The `ShipmentResponse` and `ShipmentSummaryResponse` DTOs correctly expose this as `OrderId` (no `Ref` prefix), but the domain entity and EF configuration carry the `Ref` prefix. The canonical sample — `SampleOrders/Domain/Orders/Order.cs` — uses `public Guid CustomerId` (no prefix) for its cross-module FK.

**Why the AI produced this:** The `cross-module-cache` skill and `conventions` skill both document `Ref{EntityName}Id` for cache entities, but neither explicitly states that this prefix is forbidden on aggregate root properties. The AI applied the cache-entity naming rule to the aggregate root FK. The only counter-example (`Order.CustomerId`) is a sample file, not a stated rule.

**Required fix to skill:** Add an explicit rule to the `conventions` skill "Identity Rules" section and `domain-modeling` "Aggregate Root Template": "`Ref{EntityName}Id` is for cache entities ONLY. Cross-module FK columns on aggregate roots use plain `{EntityName}Id` (e.g., `OrderId`, `CustomerId`). The `Ref` prefix signals a cross-module cache projection; aggregate roots do not receive this signal."

**Affected files:**
- `src/Modules/SampleShipments/Domain/Shipments/Shipment.cs`
- `src/Modules/SampleShipments/Application/Shipments/CreateShipment/CreateShipmentCommandHandler.cs`
- `src/Modules/SampleShipments/Application/Shipments/EventHandlers/ShipmentStatusChangedDomainEventHandler.cs`
- `src/Modules/SampleShipments/Application/Shipments/GetShipment/GetShipmentQueryHandler.cs`
- `src/Modules/SampleShipments/Application/Shipments/GetShipments/GetShipmentsQueryHandler.cs`
- `src/Modules/SampleShipments/Infrastructure/Persistence/Configurations/ShipmentConfiguration.cs`
- `src/Modules/SampleShipments/Infrastructure/Persistence/Repositories/ShipmentRepository.cs`

---

### GAP-002 — Domain event handler has no logging

| Field | Value |
|-------|-------|
| **Type** | Ambiguous guidance |
| **Severity** | MEDIUM |
| **Skill** | `logging-observability` |

**What happened:** `ShipmentStatusChangedDomainEventHandler.cs` handles domain events and publishes two integration events (`ShipmentDispatchedIntegrationEvent`, `ShipmentDeliveredIntegrationEvent`), but contains zero log statements and does not inject `ILogger`.

**Why the AI produced this:** The `logging-observability` skill's "Domain Event Handlers" section says these handlers "must log" and provides an explicit template with two `LogInformation` calls. However, the skill's Checklist does not include a checkbox for domain event handler logging — it only lists "Integration event handlers log event type + entity Id on entry." The AI appears to have applied the checklist rather than reading the body text, and the checklist omitted this requirement.

**Required fix to skill:** Add to the `logging-observability` Checklist: "[ ] Domain event handlers that publish integration events include entry log (`LogInformation` with event type + entity Id) and publish confirmation log (`LogInformation` with integration event name + entity Id)."

**Affected files:**
- `src/Modules/SampleShipments/Application/Shipments/EventHandlers/ShipmentStatusChangedDomainEventHandler.cs`

---

### GAP-003 — `ShipmentPackage` and `TrackingEvent` child factories perform no input validation

| Field | Value |
|-------|-------|
| **Type** | Missing guidance |
| **Severity** | LOW |
| **Skill** | `domain-modeling` |

**What happened:** `ShipmentPackage.Create()` and `TrackingEvent.Create()` return the entity directly (not `Result<T>`) with no guard checks. Input validation lives entirely in `AddPackageToShipmentCommandValidator`. This is functionally correct because FluentValidation runs before the handler, but it means the domain layer can be called with invalid data if invoked outside the MediatR pipeline.

**Why the AI produced this:** The `domain-modeling` skill only demonstrates `Result<T>` returns and validation for aggregate root factory methods. For child entities, the template shows inline `new {Child} { ... }` within the parent's behavioral method — no child `Create()` with validation is shown. The skill gives no guidance on whether child entity factory methods should validate and return `Result<T>`, so the AI defaulted to the simpler path.

**Required fix to skill:** Add under the domain-modeling child entity section: "Child entity factory methods that are `internal static` may return the entity directly when: (a) the parent aggregate already validates the business rule in its behavioral method, or (b) FluentValidation enforces input constraints before the handler runs. If neither of these holds, return `Result<T>`. Document the rationale in a comment."

**Affected files:**
- `src/Modules/SampleShipments/Domain/Shipments/ShipmentPackage.cs`
- `src/Modules/SampleShipments/Domain/Shipments/TrackingEvent.cs`

---

### GAP-004 — `SampleShipmentsTestFixtureBase` reimplements `IntegrationTestFixture<Program>` from scratch

| Field | Value |
|-------|-------|
| **Type** | Skill not invoked / Missing guidance |
| **Severity** | MEDIUM |
| **Skill** | `testing-integration` |

**What happened:** `SampleShipmentsTestFixtureBase` extends `WebApplicationFactory<Program>` directly and reimplements all Respawner setup, configuration override, lifecycle methods, and seeding infrastructure. The `testing-integration` skill's checklist says "Fixture inherits from `IntegrationTestFixture<Program>` (not `WebApplicationFactory` directly)." A shared `IntegrationTestFixture<TEntryPoint>` base class exists in `src/Common/test/IntegrationTests/IntegrationTestFixture.cs` and provides all this logic.

**Why the AI produced this:** The `testing-integration` skill lists `SampleOrders` integration test files as canonical examples (e.g., `SampleOrders/test/Integration/Shared/SampleOrdersTestFixtureBase.cs`). Those files **do not exist** — SampleOrders has only Domain.Tests and Application.Tests. The AI could not copy the pattern from the reference files, so it fell back to implementing the full fixture from scratch using `WebApplicationFactory<Program>` directly. The resulting code is functionally correct but duplicates ~120 lines of shared infrastructure. Minor difference: `ResolvedConnectionString` is `public` here vs `protected` in the base (required because test classes access it directly for cleanup).

**Required fix to skill:** Replace all `SampleOrders` integration test references in the skill with `SampleShipments` references (which now exist). Add an explicit warning: "The sample module references must exist on disk — verify before relying on them. If the referenced file does not exist, fall back to `IntegrationTestFixture<T>` in `src/Common/test/IntegrationTests/` as the base class, not `WebApplicationFactory<T>` directly."

**Affected files:**
- `src/Modules/SampleShipments/test/Integration/Shared/SampleShipmentsTestFixtureBase.cs`

---

### GAP-005 — `Shipment.Create()` validates `refOrderId == Guid.Empty` and returns semantic mismatch error

| Field | Value |
|-------|-------|
| **Type** | Ambiguous guidance |
| **Severity** | LOW |
| **Skill** | `domain-modeling` |

**What happened:** `Shipment.Create()` guards `if (refOrderId == Guid.Empty)` and returns `ShipmentErrors.OrderNotFound`. This is semantically misleading: `OrderNotFound` is a handler-level concept (cache lookup returned null), not a domain invariant about whether a GUID is empty. The handler already performs the null check before calling `Create()`, making this guard redundant.

**Why the AI produced this:** The `domain-modeling` skill says factory methods should validate inputs but does not distinguish between intrinsic value validation (is this string non-empty? is this decimal positive?) and existence validation (does this FK reference exist in the cache?). The AI over-applied validation to the factory, and reused an error with the wrong semantic level.

**Required fix to skill:** Add guidance under "Factory Methods": "Factory methods validate the intrinsic quality of their parameters (e.g., non-empty string, positive decimal, non-default enum). They do NOT validate FK existence — that belongs in the application handler after a cache or repository lookup. Avoid returning errors that describe external-system state (e.g., `NotFound`) from a factory method."

**Affected files:**
- `src/Modules/SampleShipments/Domain/Shipments/Shipment.cs`

---

### GAP-006 — `OrderCache.CustomerId` missing `Ref` prefix

| Field | Value |
|-------|-------|
| **Type** | Ambiguous guidance |
| **Severity** | LOW |
| **Skill** | `cross-module-cache` |

**What happened:** `OrderCache.CustomerId` does not carry the `Ref` prefix despite being a cross-module reference on a cache entity. The canonical SampleSales `OrderCache` uses `RefCustomerId`. The `cross-module-cache` skill documents the primary upsert key and notes "Additional cross-module references on the same cache: `Guid Ref{OtherEntity}Id`" — but this is a parenthetical in the rules body, not a checklist item.

**Why the AI produced this:** The phase 1 spec says to cache "Customer ID" without specifying a property name. The AI applied `Ref` correctly to `RefOrderId` (the primary lookup key, explicitly shown in the template) but missed it on the secondary cross-module ID. The note about secondary IDs is easy to overlook because it is not in the checklist.

**Required fix to skill:** Promote from body text to Checklist: "[ ] ALL cross-module ID references on the cache entity — both primary and secondary — use `Ref{EntityName}Id` (e.g., `RefOrderId`, `RefCustomerId`)." This includes the upsert key and any other module-foreign IDs stored on the same entity.

**Affected files:**
- `src/Modules/SampleShipments/Domain/OrderCache/OrderCache.cs`
- `src/Modules/SampleShipments/Infrastructure/Persistence/Configurations/OrderCacheConfiguration.cs`
- `src/Modules/SampleShipments/Infrastructure/Persistence/Repositories/OrderCacheRepository.cs`
- `src/Modules/SampleShipments/Presentation/IntegrationEvents/SampleOrders/OrderPlacedIntegrationEventHandler.cs`

---

### GAP-007 — `OrderPlacedIntegrationEventHandler` silently caches empty ship-to address fields

| Field | Value |
|-------|-------|
| **Type** | Missing guidance |
| **Severity** | LOW |
| **Skill** | `cross-module-cache` / `integration-event` |

**What happened:** The phase 1 spec says to cache the delivery address from `OrderPlaced`. The actual `OrderPlacedIntegrationEvent` from SampleOrders does not include address fields. The handler caches `ShipToName = string.Empty`, `ShipToAddressLine1 = string.Empty`, etc. with a comment acknowledging the mismatch. The result is a cache that has structural columns for address but they can never be populated via this event.

**Why the AI produced this:** Neither the `cross-module-cache` skill nor the `integration-event` skill addresses what to do when the event payload does not carry all fields the spec says to cache. The AI had no guidance, so it made a pragmatic choice (cache what's available, leave the rest empty) rather than flagging the spec gap.

**Required fix to skill:** Add to `cross-module-cache` Checklist item "All fields from the spec's 'What to cache' list are present": "If an event does not carry a field listed in 'What to cache', verify whether a different event from the same source module carries it (e.g., `OrderStatusChanged` or `OrderUpdated`). If no event covers it, document the gap explicitly — do NOT silently cache empty/default values for structural fields, as this creates misleading records and masks the spec gap."

**Affected files:**
- `src/Modules/SampleShipments/Presentation/IntegrationEvents/SampleOrders/OrderPlacedIntegrationEventHandler.cs`

---

### GAP-008 — `HttpAssert` lacks the generic `IsCreatedAsync<T>` overload

| Field | Value |
|-------|-------|
| **Type** | Missing guidance |
| **Severity** | LOW |
| **Skill** | `testing-integration` |

**What happened:** The `testing-integration` skill shows `HttpAssert.IsCreatedAsync<Guid>(response)` as the idiomatic way to assert the status and extract the response body in one call. The SampleShipments `HttpAssert.cs` only provides `Task IsCreatedAsync(HttpResponseMessage response)` (no generic). Integration tests call `IsCreatedAsync` for the status check and then call `ReadFromJsonAsync` separately to get the body.

**Why the AI produced this:** The skill references SampleOrders integration tests as canonical, but those files do not exist. The AI implemented `HttpAssert` from scratch without a reference implementation, producing a simplified version. The generic overload was documented in the skill's Key Patterns but not in its Checklist, so the AI did not flag its absence.

**Required fix to skill:** Include the `HttpAssert` generic overload signature and behavior in the skill body (not just as a prose mention in Key Patterns): "`HttpAssert.IsCreatedAsync<T>(response)` asserts HTTP 201 and deserializes `ApiEnvelope<T>.Data`, returning `T`. If the status or deserialization fails, the failure message includes the response body." Add to Checklist: "[ ] `HttpAssert` includes generic `IsCreatedAsync<T>` and `IsOkAsync<T>` overloads that deserialize and return the response body."

**Affected files:**
- `src/Modules/SampleShipments/test/Integration/Shared/HttpAssert.cs`

---

## Summary

| ID | Type | Severity | Skill | Status |
|----|------|----------|-------|--------|
| GAP-001 | Ambiguous guidance | MEDIUM | `conventions`, `domain-modeling` | Done |
| GAP-002 | Ambiguous guidance | MEDIUM | `logging-observability` | Done |
| GAP-003 | Missing guidance | LOW | `domain-modeling` | Done |
| GAP-004 | Skill not invoked / Missing guidance | MEDIUM | `testing-integration` | Done |
| GAP-005 | Ambiguous guidance | LOW | `domain-modeling` | Done |
| GAP-006 | Ambiguous guidance | LOW | `cross-module-cache` | Done |
| GAP-007 | Missing guidance | LOW | `cross-module-cache`, `integration-event` | Done |
| GAP-008 | Missing guidance | LOW | `testing-integration` | Done |
| GAP-009 | Missing guidance | MEDIUM | `new-module` | Done |

**False positives identified during analysis:**

| Claim | Verdict | Reason |
|-------|---------|--------|
| `ShipmentPackage.Create()` and `TrackingEvent.Create()` don't call `Guid.CreateVersion7()` | FALSE POSITIVE | The `Entity` base class initializes `Id = Guid.CreateVersion7()` automatically (`Entity.cs` line 15). No explicit assignment is needed or expected in child factory methods. |
| `SampleShipmentsTestFixtureBase.ResolvedConnectionString` is `public` vs `protected` in base | FALSE POSITIVE | Test cleanup code (`CreateShipmentTests`, `GetShipmentTests`) accesses `Fixture.ResolvedConnectionString` directly for Dapper-based deletes. `public` is necessary in context. |
| Comment lines containing `DateTime.UtcNow` in handlers flagged by grep | FALSE POSITIVE | These are explanatory comments, not actual usages. Both handlers correctly use `dateTimeProvider.UtcNow`. |
| `Shipment.IsValidTransition` does not include `Created → InTransit` directly | FALSE POSITIVE | The spec requires `Created → ReadyForPickup → InTransit`. Skipping ReadyForPickup is correctly rejected. The transition table matches the spec exactly. |
| `Shipment.Create()` doesn't set `Id = Guid.CreateVersion7()` explicitly | FALSE POSITIVE | `Entity` base auto-assigns `Id`. Explicit assignment is not required and would be redundant. |

---

## Phase 4 — Remediation Tasks

| # | Skill | Action | Status |
|---|-------|--------|--------|
| 1 | `conventions`, `domain-modeling` | Add explicit rule: `Ref{EntityName}Id` is cache-entity-only; aggregate root cross-module FKs use plain `{EntityName}Id` | Done |
| 2 | `logging-observability` | Add checklist item requiring entry + publish logs in domain event handlers that emit integration events | Done |
| 3 | `domain-modeling` | Clarify when child entity factory methods should validate and return `Result<T>` vs trust FluentValidation | Done |
| 4 | `testing-integration` | Replace dead SampleOrders integration test references with SampleShipments; add `IntegrationTestFixture<T>` inheritance requirement and fallback guidance | Done |
| 5 | `domain-modeling` | Add rule: FK existence validation (e.g., cache lookup) belongs in the handler, not the domain factory; domain factories validate intrinsic value properties only | Done |
| 6 | `cross-module-cache` | Promote secondary cross-module `Ref{EntityName}Id` requirement from body text to Checklist item | Done |
| 7 | `cross-module-cache`, `integration-event` | Add guidance for spec-vs-event field mismatch: verify other events, document the gap, do not silently cache empty strings | Done |
| 8 | `testing-integration` | Add `HttpAssert` generic overload signatures and checklist item | Done |
| 9 | `new-module` | Add Step 3 (Update CI Pipeline) and checklist item: add new module to `.github/workflows/build.yml` `matrix.module` list | Done |
