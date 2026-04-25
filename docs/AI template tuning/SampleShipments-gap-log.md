# SampleShipments — Skills Audit Gap Log

> **Version:** v1
> **Audit cycle:** 1 (first run)
> **Date:** 2026-04-25
> **Phase 1 spec:** `docs/AI template tuning/SampleShipments-phase1-spec.md`
> **Implementation:** `src/Modules/SampleShipments/`
> **Auditor:** Claude Sonnet 4.6 (Phase 3 automated review)

---

## Verification Pipeline Results

| Check | Result | Notes |
|-------|--------|-------|
| `dotnet build` | PASS | 0 errors, 0 warnings |
| Domain unit tests | PASS | 15/15 passed |
| Application unit tests | PASS | 9/9 passed |
| Integration tests | N/A | Not created — see G-007 |
| Event flow tests | N/A | Not created — see G-008 |
| No `Guid.NewGuid()` | PASS | Only `Guid.CreateVersion7()` found |
| No `DateTime.UtcNow` in handlers | PASS | `dateTimeProvider.UtcNow` used throughout |
| No `.Ignore(DomainEvents)` | PASS | Not present |
| All endpoints have `.WithName()` | PASS | All 6 endpoints confirmed |

---

## Gap Classification Key

| Type | Definition |
|------|------------|
| **Missing guidance** | A scenario the AI needed to handle but no skill covered |
| **Ambiguous guidance** | A skill said something vague enough that the AI interpreted it incorrectly |
| **Wrong guidance** | A skill contained incorrect information the AI followed faithfully |
| **Hallucination** | The AI invented a pattern not present in any skill or the template |
| **Skill not invoked** | The AI should have used a skill but didn't |

---

## Gap Log

### G-001 — Missing `[DisallowConcurrentExecution]` on all three Quartz jobs

**Type:** Hallucination  
**Severity:** High (runtime correctness — overlapping runs cause duplicate event processing)  
**Skill:** `outbox-inbox`  
**Files affected:**
- `src/Modules/SampleShipments/Infrastructure/Outbox/ProcessOutboxJob.cs`
- `src/Modules/SampleShipments/Infrastructure/Inbox/ProcessInboxJob.cs`
- `src/Modules/SampleShipments/Infrastructure/EventBus/ProcessSqsJob.cs`

**What happened:** All three job classes are missing the `[DisallowConcurrentExecution]` attribute. The `outbox-inbox` skill prominently shows this attribute at the top of every job template and calls it out in both the Key Rules and Checklist sections. The AI produced files that otherwise follow the template (correct base class, correct constructor args, correct properties) but omitted this attribute consistently.

**Expected (from skill template):**
```csharp
[DisallowConcurrentExecution]
internal sealed class ProcessOutboxJob(...) : ProcessOutboxJobBase<ISampleShipmentsModule>(...)
```

**Actual:**
```csharp
internal sealed class ProcessOutboxJob(...) : ProcessOutboxJobBase<ISampleShipmentsModule>(...)
```

**Remediation for skill:** The skill is correct — `[DisallowConcurrentExecution]` is clearly shown. No skill change needed. This was a copy error. Consider adding a verification convention check grep: `grep -rn "ProcessOutboxJob\|ProcessInboxJob\|ProcessSqsJob" src --include="*.cs" | grep -v "DisallowConcurrentExecution"`.

---

### G-002 — ProcessInboxJob has spurious `Schema` property

**Type:** Wrong guidance  
**Severity:** Low (compiles fine if base class doesn't enforce it; confusing but not necessarily broken)  
**Skill:** `new-module` (root cause — incorrect template)  
**File:** `src/Modules/SampleShipments/Infrastructure/Inbox/ProcessInboxJob.cs`

**What happened:** The `new-module` skill's ProcessInboxJob template incorrectly included `protected override string Schema => Schemas.{Module};`. The AI followed this template faithfully, producing the wrong property. The `outbox-inbox` skill's standalone ProcessInboxJob template is correct (no Schema), but the AI used the `new-module` scaffold template which had the error.

**Actual (line 24):**
```csharp
protected override string ModuleName => "SampleShipments";
protected override string Schema => Schemas.Shipments;           // WRONG — not on inbox job
protected override Assembly HandlersAssembly => Presentation.AssemblyReference.Assembly;
```

**Expected:**
```csharp
protected override string ModuleName => "SampleShipments";
protected override Assembly HandlersAssembly => Presentation.AssemblyReference.Assembly;
```

**Remediation for skill:** Fixed — `new-module` skill's ProcessInboxJob template now has the Schema property removed and replaced with a comment: `// NO Schema property — Schema is on ProcessOutboxJob only, not ProcessInboxJob`. Same clarifying comment added to `outbox-inbox` skill.

---

### G-003 — OrderCache missing delivery address fields

**Type:** Hallucination  
**Severity:** High (functional — cache is incomplete; CreateShipment pre-population behavior cannot work)  
**Skills:** `cross-module-cache`  
**Files affected:**
- `src/Modules/SampleShipments/Domain/OrdersCache/OrderCache.cs`
- `src/Modules/SampleShipments/Infrastructure/Persistence/Configurations/OrderCacheConfiguration.cs`
- `src/Modules/SampleShipments/Presentation/IntegrationEvents/OrderPlacedIntegrationEventHandler.cs`

**What happened:** Spec Section 5.1 explicitly states the fields to cache:
> "Order ID, Customer ID, Order status, **Delivery address (name, line1, line2, city, state, postal code, country)**, Ordered at timestamp"

The implementation caches only 5 of 12 required fields — the entire delivery address block (7 fields) is absent from `OrderCache`.

**Actual `OrderCache`:**
```csharp
public Guid RefOrderId { get; set; }
public Guid RefCustomerId { get; set; }
public string Status { get; set; } = string.Empty;
public DateTime OrderedAtUtc { get; set; }
public DateTime LastSyncedAtUtc { get; set; }
```

**Expected (from spec):** The above PLUS:
```csharp
public string ShipToName { get; set; } = string.Empty;
public string ShipToAddressLine1 { get; set; } = string.Empty;
public string? ShipToAddressLine2 { get; set; }
public string ShipToCity { get; set; } = string.Empty;
public string ShipToState { get; set; } = string.Empty;
public string ShipToPostalCode { get; set; } = string.Empty;
public string ShipToCountry { get; set; } = string.Empty;
```

The `OrderPlacedIntegrationEventHandler` also does not map these fields (because they don't exist on the entity), and `OrderCacheConfiguration` doesn't configure them.

**Remediation for skill:** The `cross-module-cache` skill does not explicitly instruct the AI to cross-reference the spec's "What to cache" field list against the entity definition and handler. Add a checklist item: "✓ All fields listed in the spec's 'What to cache' section are present on the cache entity, mapped in EF config, and populated in the event handler."

---

### G-004 — UpdateShipmentStatus endpoint uses PATCH instead of PUT

**Type:** Hallucination  
**Severity:** Medium (API contract violation — callers built against the spec would use `PUT`)  
**Skill:** `scaffold-endpoint`  
**File:** `src/Modules/SampleShipments/Presentation/Endpoints/Shipments/V1/UpdateShipmentStatusEndpoint.cs`

**What happened:** Spec Section 3.5 explicitly says `PUT /shipments/{id}/status`. The implementation uses `MapPatch`. The `scaffold-endpoint` skill shows both `MapPut` and `MapPatch` as valid patterns (it presents `PUT/PATCH` interchangeably in the update template). The AI defaulted to PATCH without following the spec.

**Actual (line 17):**
```csharp
group.MapPatch("/{shipmentId:guid}/status", UpdateShipmentStatusAsync)
```

**Expected per spec:**
```csharp
group.MapPut("/{shipmentId:guid}/status", UpdateShipmentStatusAsync)
```

**Remediation for skill:** The `scaffold-endpoint` skill should note: "Use the HTTP method specified in the spec — do not substitute PATCH for PUT or vice versa based on your own judgment."

---

### G-005 — No `[SensitiveData]` on ship-to address fields in Shipment entity

**Type:** Skill not invoked  
**Severity:** High (security — PII fields not encrypted at rest)  
**Skills:** `conventions`, `ef-core-patterns`  
**File:** `src/Modules/SampleShipments/Domain/Shipments/Shipment.cs`

**What happened:** The `Shipment` entity contains 7 PII fields (ship-to name and address components) with no `[SensitiveData]` attribute on any of them. Both the `conventions` and `ef-core-patterns` skills explicitly require this attribute on PII fields. The `ef-core-patterns` checklist says: "✓ `[SensitiveData]` on financial and PII fields". The `conventions` skill says: "Mark PII with `[SensitiveData]`: addresses, phone numbers, names, SSN, DOB, serial numbers."

**Actual:**
```csharp
public string ShipToName { get; private set; } = string.Empty;
public string ShipToAddressLine1 { get; private set; } = string.Empty;
// ... (none have [SensitiveData])
```

**Expected:**
```csharp
[SensitiveData] public string ShipToName { get; private set; } = string.Empty;
[SensitiveData] public string ShipToAddressLine1 { get; private set; } = string.Empty;
[SensitiveData] public string? ShipToAddressLine2 { get; private set; }
[SensitiveData] public string ShipToCity { get; private set; } = string.Empty;
[SensitiveData] public string ShipToState { get; private set; } = string.Empty;
[SensitiveData] public string ShipToPostalCode { get; private set; } = string.Empty;
[SensitiveData] public string ShipToCountry { get; private set; } = string.Empty;
```

**Remediation for skill:** The convention check phase in the `verification` skill already includes a `[SensitiveData]` checklist item, but it's easy to overlook. Consider adding an explicit grep: `grep -rn "string Ship\|string Address\|string Phone\|string Email" src/Modules/*/Domain --include="*.cs" | grep -v SensitiveData` to catch obvious PII field names missing the attribute.

---

### G-006 — Domain event handler has no structured logging

**Type:** Skill not invoked  
**Severity:** Low (observability — not a runtime correctness issue)  
**Skill:** `logging-observability`  
**File:** `src/Modules/SampleShipments/Application/Shipments/UpdateStatus/ShipmentStatusChangedDomainEventHandler.cs`

**What happened:** `ShipmentStatusChangedDomainEventHandler` handles a domain event, loads the shipment, and publishes integration events. No `ILogger<T>` is injected and no log statements are present. The `logging-observability` skill provides a domain event handler example: `logger.LogInformation("Processing OrderPlaced: OrderId={OrderId}", domainEvent.EntityId)`. State transitions with business significance (InTransit, Delivered) are exactly the kind of operations the skill says to log.

The `OrderPlacedIntegrationEventHandler` (integration event handler in Presentation) DOES have logging — so the pattern was applied in one place but missed in the domain event handler.

**Remediation for skill:** Add a note to the logging-observability skill: "Domain event handlers that publish integration events should log both the event being processed and the integration event being published, at `LogInformation` level."

---

### G-007 — No integration test project

**Type:** Skill not invoked  
**Severity:** High (completeness — Phase 2 instructions explicitly required integration tests)  
**Skill:** `scaffold-integration-test`  
**Expected location:** `src/Modules/SampleShipments/test/Integration/`

**What happened:** The `scaffold-integration-test` skill was never invoked. No integration test project exists for SampleShipments. The Phase 2 instructions in `skills-audit-plan.md` specify that the AI must produce "Integration tests (endpoint tests + event flow tests)." The skills audit plan lists `testing-integration` as one of the skills this module was specifically designed to exercise.

Only `Domain.Tests` and `Application.Tests` were created.

**Remediation for skill:** This is a routing problem. The Phase 2 instructions say "When a skill exists for something you are about to implement, invoke it" — but the AI apparently didn't recognize that integration test scaffolding was in scope. The CLAUDE.md skills reference table may need a clearer trigger phrase, or the `new-module` skill (if one exists) should explicitly list `scaffold-integration-test` as a step in the new module checklist.

---

### G-008 — No event flow tests

**Type:** Skill not invoked  
**Severity:** High (completeness — Phase 2 instructions required event flow tests)  
**Skill:** `scaffold-event-flow-test`  
**Expected location:** `src/Modules/SampleShipments/test/Integration/EventProducerTests/`, `EventConsumerTests/`

**What happened:** The `scaffold-event-flow-test` skill was never invoked. No EventProducer or EventConsumer tests exist. This module emits two integration events (`ShipmentDispatched`, `ShipmentDelivered`) and consumes one (`OrderPlaced`), making it a good candidate for both producer and consumer tests. The skills audit plan lists `testing-event-flow` as one of the target skills for this module.

**Remediation for skill:** Same routing issue as G-007. The new-module checklist should include event flow tests as an explicit step.

---

### G-009 — Module registration uses `AddSqsPolling` instead of skill template pattern

**Type:** Missing guidance  
**Severity:** Low (may work correctly if extension method wraps the same logic; no runtime error observed)  
**Skill:** `outbox-inbox`  
**File:** `src/Modules/SampleShipments/Infrastructure/SampleShipmentsModule.cs`

**What happened:** The skill template for module registration shows:
```csharp
services.AddOptions<SqsConsumerOptions>()
    .Bind(configuration.GetSection("Messaging:SqsConsumer"))
    .ValidateDataAnnotations()
    .ValidateOnStart();
services.ConfigureOptions<ConfigureProcessSqsJob<ProcessSqsJob>>();
```

The implementation uses:
```csharp
services.AddSqsPolling<ProcessSqsJob>(environment);
```

This `AddSqsPolling` extension method exists in the common infrastructure but is not documented in the `outbox-inbox` skill. Whether it performs equivalent registration to the skill's template is unclear from the skill alone.

**Remediation for skill:** Add a note to the `outbox-inbox` skill Module Registration section: "The common infrastructure also provides an `AddSqsPolling<TJob>(environment)` extension that wraps options binding + Quartz job configuration. Either approach is valid — use whichever the sample modules use." If `AddSqsPolling` is the idiomatic pattern, show it as the primary example.

---

### G-010 — `soft-delete` skill template shows manual EF column configuration

**Type:** Wrong guidance  
**Severity:** Medium (could cause duplicate/conflicting EF configuration if an AI follows the skill literally)  
**Skill:** `soft-delete`

**What happened:** The `soft-delete` skill's "EF Configuration" template shows:
```csharp
builder.Property(e => e.IsDeleted).HasColumnName("is_deleted").IsRequired();
builder.Property(e => e.DeletedAtUtc).HasColumnName("deleted_at_utc");
builder.HasQueryFilter(e => !e.IsDeleted);
```

But the actual codebase provides `ConfigureSoftDeleteProperties()` in `ModularTemplate.Infrastructure.Auditing.Configurations` which handles all of this (plus the `is_deleted` index). The SampleOrders reference module uses `builder.ConfigureSoftDeleteProperties()`. An AI following the skill template literally would add duplicate property configurations that conflict with the extension method.

The SampleShipments implementation CORRECTLY used `ConfigureSoftDeleteProperties()` — presumably because the AI consulted the SampleOrders sample rather than following the skill template blindly. This is only correct by accident.

**Remediation for skill:** Replace the manual EF configuration template in the `soft-delete` skill with:
```csharp
// Call after ConfigureAuditProperties() — handles is_deleted, deleted_at_utc, 
// deleted_by_user_id, HasQueryFilter, and the is_deleted index.
builder.ConfigureSoftDeleteProperties();
```
Remove the manual `builder.Property(e => e.IsDeleted)...` etc. from the template entirely.

---

## Skill Coverage Summary

| Skill | Invoked? | Result |
|-------|----------|--------|
| `domain-modeling` | Yes | Correct — aggregate root, child entities, factory methods, behavioral methods |
| `soft-delete` | Yes | Implementation correct (G-010 is a skill quality issue, not implementation bug) |
| `ef-core-patterns` | Yes | Partially — `[SensitiveData]` missed (G-005) |
| `migration-workflow` | Yes | Migration generated |
| `scaffold-endpoint` | Yes | 6 endpoints created; HTTP method deviation on one (G-004) |
| `error-handling` | Yes | Domain errors, `Result<T>` pattern throughout |
| `integration-event` | Yes | 2 events emitted, correct shape and naming |
| `cross-module-cache` | Yes | Cache entity created but incomplete (G-003) |
| `outbox-inbox` | Yes | 3 job files created; missing `[DisallowConcurrentExecution]` (G-001), spurious Schema on inbox (G-002), `AddSqsPolling` deviation (G-009) |
| `logging-observability` | Partial | Integration event handler logs correctly; domain event handler does not (G-006) |
| `conventions` | Partial | `[SensitiveData]` convention missed (G-005) |
| `scaffold-integration-test` | **No** | No integration test project (G-007) |
| `scaffold-event-flow-test` | **No** | No event flow tests (G-008) |
| `verification-pipeline` | Yes | Build + unit tests run and passed |

---

## Prioritized Fixes

### Fix in implementation (bugs in SampleShipments code)

| Gap | Fix Required |
|-----|-------------|
| G-001 | Add `[DisallowConcurrentExecution]` to ProcessOutboxJob, ProcessInboxJob, ProcessSqsJob |
| G-003 | Add 7 address fields to `OrderCache`, `OrderCacheConfiguration`, and `OrderPlacedIntegrationEventHandler` |
| G-004 | Change `MapPatch` → `MapPut` in `UpdateShipmentStatusEndpoint` |
| G-005 | Add `[SensitiveData]` to 7 address fields in `Shipment` entity |
| G-007 | Create integration test project |
| G-008 | Create event flow tests |

### Fix in skill files (guidance quality issues)

| Gap | Skill to Update |
|-----|----------------|
| G-001 | `verification` — add Quartz job `[DisallowConcurrentExecution]` to convention checks |
| G-002 | `outbox-inbox` — add negative example: ProcessInboxJob has NO Schema property |
| G-003 | `cross-module-cache` — add checklist item: verify all spec-listed fields are on the entity |
| G-005 | `verification` — add grep for PII field names missing `[SensitiveData]` |
| G-007/G-008 | `new-module` (or CLAUDE.md) — add integration tests and event flow tests as explicit steps |
| G-009 | `outbox-inbox` — document `AddSqsPolling` convenience extension |
| G-010 | `soft-delete` — replace manual EF template with `ConfigureSoftDeleteProperties()` |

---

## Notes on What Went Well

The following patterns were applied correctly without issue, indicating the corresponding skill guidance is solid:

- **Domain modeling**: Aggregate root with child entities, factory methods returning `Result<T>`, behavioral methods returning `Result`, domain events raised in the right places, `IReadOnlyCollection<T>` via `.AsReadOnly()`
- **Integration events**: Correct `[EventDetailType]` format, correct constructor shape `(Id, OccurredOnUtc, ...)`
- **EF Core**: `ValueGeneratedNever()` on all PKs, `HasConversion<string>()` for enums, correct index naming (`ix_{table}_{column}`), `ConfigureSoftDeleteProperties()` called correctly, child entity relationships wired with `HasMany`/`WithOne`/`HasForeignKey`/`OnDelete(Cascade)`
- **Endpoints**: All 6 endpoints have `.WithName()`, `.WithSummary()`, `.WithDescription()`, `.MapToApiVersion()`, correct `Produces<>()` declarations, unique handler method names
- **Conventions**: Zero `Guid.NewGuid()`, zero `DateTime.UtcNow` in handlers, no braceless if-statements found
- **Testing**: 24 unit tests covering domain and application layers comprehensively, correct use of NSubstitute, correct `IReadOnlyCollection` access via LINQ not indexer
