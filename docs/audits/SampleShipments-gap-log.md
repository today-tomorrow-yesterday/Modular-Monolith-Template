# SampleShipments Skills Audit — Gap Log

**Module:** SampleShipments  
**Audit phase:** Phase 3 — Validation and Gap Analysis  
**Date:** 2026-04-25  
**Spec:** `docs/audits/SampleShipments-spec.md`

---

## Verification Pipeline Results

| Phase | Result | Notes |
|-------|--------|-------|
| `dotnet build` | PASS | Zero errors after Phase 2 fixes |
| Domain unit tests | PASS | 22 tests — all pass |
| Application unit tests | PASS | 13 tests — all pass |
| Architecture tests | PASS | SampleShipments added to test project |
| Integration tests | NOT RUN | No integration test project created |
| Event flow tests | NOT RUN | No event flow tests created |

**Convention checks:**

| Check | Result | Notes |
|-------|--------|-------|
| No `Guid.NewGuid()` | PASS | All GUIDs use `Guid.CreateVersion7()` |
| All `if` statements have braces | PASS | |
| `Ref{Entity}Id` on cache entities | PASS | `RefOrderId` on `OrderCache` |
| Upsert matches on `Ref{Entity}Id` | PASS | `OrderCacheRepository` matches on `RefOrderId` |
| `[SensitiveData]` on PII fields | PASS | Address + name fields marked |
| Every endpoint has `.WithName()` | PASS | All 6 endpoints verified |
| No `DateTime.UtcNow` in handlers | FLAG | Lines 159, 189 of `Shipment.cs` (domain entity, not handler — see GAP-003) |
| `[DisallowConcurrentExecution]` on jobs | PASS | Inherited from base classes |
| ProcessInboxJob has no Schema | N/A | Checklist item is wrong — see GAP-002 |

---

## Gaps Found

### GAP-001 — Cache entity declared as ICacheProjection only; must extend Entity

| Field | Value |
|-------|-------|
| **Type** | Wrong guidance |
| **Severity** | HIGH |
| **Skill** | `cross-module-cache` |

**What happened:**

The `OrderCache` entity was declared as `ICacheProjection` only:

```csharp
// OrderCache.cs — WRONG
public sealed class OrderCache : ICacheProjection
{
    public Guid Id { get; set; }  // manually declared, defaults to Guid.Empty
    ...
}
```

The project convention is that **every entity extends the base `Entity` class** — no exceptions. `Entity` provides `Guid Id { get; protected set; } = Guid.CreateVersion7()` in its property initializer. When `ICacheProjection` is used alone, `Id` is a plain property that defaults to `Guid.Empty`, resulting in a broken insert with `ValueGeneratedNever()`.

**Why the AI produced this:**

The `cross-module-cache` skill offered an `ICacheProjection`-only template as the "simple/most common" option, implying that extending `Entity` was optional. The AI followed the simpler template.

**Required fix to skill:**

Remove the `ICacheProjection`-only template. Every cache entity must be `Entity, ICacheProjection`. `Entity` provides the auto-assigned Id — do NOT declare a separate `Id` property in the cache entity.

```csharp
// CORRECT
public sealed class {SourceEntity}Cache : Entity, ICacheProjection
{
    public Guid Ref{SourceEntity}Id { get; set; }
    public string Field1 { get; set; } = string.Empty;
    public DateTime LastSyncedAtUtc { get; set; }
}
```

**Affected files:** `src/Modules/SampleShipments/Domain/OrdersCache/OrderCache.cs`

---

### GAP-002 — Verification checklist falsely states ProcessInboxJob has no Schema property

| Field | Value |
|-------|-------|
| **Type** | Wrong guidance |
| **Severity** | MEDIUM |
| **Skill** | `verification` |

**What happened:**

The verification skill checklist (line 121) states:

> `ProcessInboxJob has NO Schema property — only ProcessOutboxJob has Schema`

This is factually incorrect. `ProcessInboxJobBase` declares `protected abstract string Schema { get; }` alongside `protected abstract string ModuleName { get; }`. Both derived jobs are required to implement `Schema`. The `ProcessInboxJob` in SampleShipments correctly provides:

```csharp
protected override string ModuleName => "SampleShipments";
protected override string Schema => Schemas.Shipments;
protected override Assembly HandlersAssembly => Presentation.AssemblyReference.Assembly;
```

**Why the AI produced correct code despite wrong guidance:**

The AI read the `ProcessInboxJobBase` source directly and followed the abstract contract rather than the skill checklist. The wrong checklist item was not acted on.

**Risk if followed:** If a future AI session reads only the verification checklist and removes `Schema` from `ProcessInboxJob`, the code will fail to compile with CS0534 (does not implement inherited abstract member).

**Required fix to skill:**

Replace the incorrect checklist item:

```
- [ ] ProcessInboxJob has NO Schema property — only ProcessOutboxJob has Schema
```

with:

```
- [ ] Both ProcessOutboxJob and ProcessInboxJob implement Schema — it is abstract in both base classes
```

---

### GAP-003 — DateTime.UtcNow in domain entity optional-parameter fallback not addressed

| Field | Value |
|-------|-------|
| **Type** | Ambiguous guidance |
| **Severity** | MEDIUM |
| **Skill** | `verification` |

**What happened:**

The verification skill says "No `DateTime.UtcNow` in handlers" and provides this grep:

```bash
grep -rn "DateTime.UtcNow" src/Modules/ --include="*.cs" | grep -v test
```

The grep catches two usages in `Shipment.cs` (domain entity, not a handler):

```csharp
// Shipment.cs line 159
var eventTime = occurredAtUtc ?? DateTime.UtcNow;

// Shipment.cs line 189
CancelledAtUtc = cancelledAtUtc ?? DateTime.UtcNow;
```

These are not handler-level usages — they are fallback defaults in domain entity methods that accept optional `DateTime?` parameters. The skill does not address whether this is acceptable. The correct pattern is for the command handler to always resolve the timestamp via `IDateTimeProvider` before calling the domain method, so the domain entity never reaches the fallback:

```csharp
// Handler — correct pattern (not shown in any skill)
shipment.TransitionTo(
    command.NewStatus,
    command.TrackingDescription,
    command.OccurredAtUtc ?? _dateTimeProvider.UtcNow);  // resolve here, not in domain
```

Without this guidance, the domain entity silently uses `DateTime.UtcNow` in production whenever the caller passes `null`, making the timestamp non-deterministic and impossible to test without mocking static methods.

**Required fix to skill:**

Clarify the "no `DateTime.UtcNow`" rule with guidance on the domain method boundary:

> When a domain method accepts an optional `DateTime?` for event timestamps, the **handler** must resolve it before calling the method — pass `command.Timestamp ?? _dateTimeProvider.UtcNow`, never `null`. Domain entity methods must not contain `DateTime.UtcNow` as a fallback.

**Affected files:** `Shipment.cs` lines 159, 189; `UpdateShipmentStatusCommandHandler.cs`, `CancelShipmentCommandHandler.cs`

---

### GAP-004 — Integration tests and event flow tests not produced

| Field | Value |
|-------|-------|
| **Type** | Skill not invoked |
| **Severity** | HIGH |
| **Skill** | `testing-integration`, `testing-event-flow` |

**What happened:**

The Phase 2 implementation produced domain tests (22) and application unit tests (13) but no integration tests and no event flow tests. The skills `testing-integration` and `testing-event-flow` were never invoked.

The module spec called for endpoints and integration events — both are exercisable via integration tests and event producer tests respectively. The verification pipeline's Phase 3 (`dotnet test --filter FullyQualifiedName~Integration`) produces no output because no such project exists.

**Why the AI skipped these:**

The implementation session completed the domain, application, infrastructure, and presentation layers before running the verification skill. At that point, the session was focused on completing the build pipeline. The `testing-integration` and `testing-event-flow` skills were never routed to.

**Required fix:**

1. Add explicit checklist items to the `verification` skill noting that an integration test project and at least one event flow test are required outputs
2. Consider adding "Required output: integration test project + event flow test" to the Phase 2 prompt template in `skills-audit-plan.md`
3. Optionally: add these to the `new-module` skill's scaffold checklist so the AI creates stub test projects at the start

---

### GAP-005 — SensitiveData encryption guidance does not warn against manual HasConversion

| Field | Value |
|-------|-------|
| **Type** | Ambiguous guidance |
| **Severity** | MEDIUM |
| **Skill** | `ef-core-patterns` |

**What happened:**

The initial `ShipmentConfiguration.cs` applied `HasConversion(new SensitiveDataConverter())` manually to all six address fields:

```csharp
// Wrong — initially generated
builder.Property(s => s.ShipToName)
    .HasConversion(new SensitiveDataConverter())
    .HasMaxLength(200)
    .IsRequired();
```

`ModuleDbContext.OnModelCreating` already applies `EncryptionValueConverter` to every property marked `[SensitiveData]` — manual `HasConversion()` in EF configurations is redundant and applies the converter twice. This was caught and fixed during Phase 2.

**Why the AI generated this:**

The `ef-core-patterns` skill says `[SensitiveData]` fields are "automatically encrypted at rest." However, the same section mentions `HasConversion` in the context of JSONB fields:

```
// For JSONB fields, use JsonEncryptionValueConverter in the EF config
```

The AI interpreted this as a general pattern — "SensitiveData fields need a converter; JSONB fields use JsonEncryptionValueConverter; therefore I should add HasConversion for non-JSONB sensitive fields too." The distinction between "automatic via base class" and "manual for JSONB only" was not explicit enough.

**Required fix to skill:**

Add a negative example with an explicit prohibition:

> **DO NOT** add `.HasConversion()` for `[SensitiveData]` fields in EF configurations. The `ModuleDbContext` applies `EncryptionValueConverter` automatically to all `[SensitiveData]` properties in `OnModelCreating`. Only use `HasConversion` or `JsonEncryptionValueConverter` in EF config for **JSONB-typed** fields that need versioned deserialization (a different concern).
>
> ```csharp
> // ❌ WRONG — SensitiveData is applied automatically, not here
> builder.Property(e => e.Address).HasConversion(new SensitiveDataConverter()).HasMaxLength(300);
>
> // ✅ CORRECT — mark in entity, EF picks it up automatically
> [SensitiveData] public string Address { get; private set; } = string.Empty;
> // In EF config:
> builder.Property(e => e.Address).HasMaxLength(300).IsRequired();
> ```

---

### GAP-006 — No dedicated executable host project created

| Field | Value |
|-------|-------|
| **Type** | Missing guidance |
| **Severity** | HIGH |
| **Skill** | `new-module` |

**What happened:**

SampleShipments wired itself into the shared `src/Api/Host/` project (Program.cs, ModuleExtensions.cs, Api.csproj) but never created its own dedicated `src/Api/Host.SampleShipments/` executable. Every other module has its own runnable host: `Host.SampleOrders` and `Host.SampleSales` each produce a self-contained executable with their own Program.cs, Dockerfile, launchSettings.json, and per-environment appsettings files.

Without the dedicated host, SampleShipments cannot be run or deployed independently, the Dockerfile doesn't exist, and there's no launch profile in Visual Studio/Rider to start the module.

**Why the AI produced this:**

The `new-module` skill's "Step 3: Wire Into API Host" described wiring into `src/Api/Host/` (the shared host) only. It contained no mention of creating a dedicated `Host.{Module}` project. The AI followed the skill exactly.

**Required fix to skill:**

Add a full "Dedicated API Host" section to Step 1 showing the csproj, Program.cs, launchSettings.json, appsettings files, and Dockerfile. Add the host project to Step 2 (`dotnet sln add`). Update the migration command to use `--startup-project src/Api/Host.{Module}`. Update the checklist.

---

## Summary

| ID | Type | Severity | Skill | Status |
|----|------|----------|-------|--------|
| GAP-001 | Wrong guidance | HIGH | `cross-module-cache` | Fixed — skill updated to require `Entity, ICacheProjection` |
| GAP-002 | Wrong guidance | MEDIUM | `verification` | Fixed — skill updated |
| GAP-003 | Ambiguous guidance | MEDIUM | `verification` | Fixed — skill updated |
| GAP-004 | Skill not invoked | HIGH | `testing-integration`, `testing-event-flow` | Open — no integration or event-flow tests |
| GAP-005 | Ambiguous guidance | MEDIUM | `ef-core-patterns` | Fixed — skill updated |
| GAP-006 | Missing guidance | HIGH | `new-module` | Fixed — dedicated host section added to skill |

**False positives identified during analysis:**

| Claim | Verdict | Reason |
|-------|---------|--------|
| "Entity Id not auto-assigned in factory" | FALSE POSITIVE | `Entity` base property initializer sets `Id = Guid.CreateVersion7()` automatically |
| "`[DisallowConcurrentExecution]` missing from jobs" | FALSE POSITIVE | Attribute is on base classes; derived jobs inherit it |
| "`ProcessInboxJob` Schema property wrong" | FALSE POSITIVE (inverted) | Base class requires it as abstract; implementation is correct |
| "`ValueGeneratedNever()` missing from OrderCache" | FALSE POSITIVE | `OrderCacheConfiguration` includes it at line 7 |

---

## Phase 4 — Remediation Tasks

| # | Skill | Action | Status |
|---|-------|--------|--------|
| 1 | `cross-module-cache` | Remove ICacheProjection-only template; all cache entities must extend `Entity, ICacheProjection` | Done |
| 2 | `verification` | Correct ProcessInboxJob Schema checklist item | Done |
| 3 | `verification` | Add guidance: handlers resolve datetime via IDateTimeProvider before calling domain methods | Done |
| 4 | `testing-integration`, `testing-event-flow` | Add requirement to verification checklist; add test stubs to new-module scaffold | Partial — checklist not yet added |
| 5 | `ef-core-patterns` | Add explicit prohibition on `HasConversion` for `[SensitiveData]` fields | Done |
| 6 | `new-module` | Add full dedicated `Host.{Module}` project to scaffold; fix migration startup-project | Done |
| 7 | `outbox-inbox` | Fix wrong comment on ProcessInboxJob Schema; fix checklist item | Done |
