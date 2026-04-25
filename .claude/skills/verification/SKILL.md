---
name: verification-pipeline
description: Use after completing implementation work to verify everything is correct before committing - runs build, tests, and convention checks in sequence
---

# Verification Pipeline

## Concept

Run this pipeline after completing any implementation work. It catches the classes of bugs the compiler misses: wrong GUID generation (`NewGuid` instead of `CreateVersion7`), missing `{.WithName()}` on endpoints, braceless if-statements, and missing domain events. Each phase must pass before proceeding to the next — don't skip ahead to integration tests if unit tests fail.

## Sample Module Reference

> The sample modules already pass this pipeline. Use them as the baseline — if a new change breaks any phase against SampleOrders or SampleSales, investigate before proceeding.

| What | Location |
|------|----------|
| SampleOrders domain tests | `src/Modules/SampleOrders/test/Domain.Tests/` |
| SampleOrders application tests | `src/Modules/SampleOrders/test/Application.Tests/` |
| SampleSales domain tests | `src/Modules/SampleSales/test/Domain.Tests/` |

---

## Phase 1: Build

```bash
dotnet build
```

Zero errors, zero warnings (where possible). Fix all `CS` errors before continuing.

---

## Phase 2: Run Unit Tests

```bash
dotnet test --filter "FullyQualifiedName~Domain.Tests|FullyQualifiedName~Application.Tests" --no-build -v q
```

All domain and application tests must pass. If tests fail, fix the implementation — do not modify tests to make them pass unless the test itself is wrong.

---

## Phase 3: Run Integration Tests (if available)

```bash
dotnet test --filter "FullyQualifiedName~Integration" --no-build -v q
```

Requires database connection. Skip if no integration test infrastructure exists yet for the module.

---

## Phase 4: Convention Check

Manually verify these — they cause subtle bugs the compiler won't catch:

- [ ] **No `Guid.NewGuid()` in production code** — must be `Guid.CreateVersion7()` everywhere
- [ ] **All if statements have curly braces** — no braceless single-line returns
- [ ] **Cache entities use `Ref{Entity}Id`** — e.g., `RefProductId`, `RefOrderId`
- [ ] **Upserts match on `Ref{Entity}Id`** — not on an unrelated key
- [ ] **`[SensitiveData]` on financial/PII fields** — prices, addresses, DOB, phone, email
- [ ] **Every endpoint has `.WithName()`** — Swagger breaks without it

Quick grep commands:

```bash
# Find Guid.NewGuid() (must be Guid.CreateVersion7())
grep -rn "Guid.NewGuid" src/Modules/ --include="*.cs" | grep -v test | grep -v Migration

# Find braceless if statements
grep -Pn "^\s+if\s*\(.*\)\s*$" src/Modules/*/Domain/ --include="*.cs" -A1 | grep -v "{"

# Find .Ignore(DomainEvents) (causes errors — EF skips it automatically)
grep -rn "Ignore.*DomainEvents" src/Modules/ --include="*.cs"

# Find DateTime.UtcNow in handlers (should be dateTimeProvider.UtcNow)
grep -rn "DateTime.UtcNow" src/Modules/ --include="*.cs" | grep -v test
# NOTE: DateTime.UtcNow is NEVER acceptable in handlers or domain entity methods.
# When a domain method accepts an optional DateTime? for event timestamps, the HANDLER
# must resolve it before calling: command.OccurredAtUtc ?? _dateTimeProvider.UtcNow
# Domain methods must not contain DateTime.UtcNow as a fallback default.

# Find Quartz job classes missing [DisallowConcurrentExecution]
grep -rn "class Process.*Job" src/Modules/ --include="*.cs" -l | xargs grep -rL "DisallowConcurrentExecution"

# Find PII/address/financial fields missing [SensitiveData]
grep -rn "public.*string.*\(Name\|Address\|Phone\|Email\|Ssn\|TaxId\)" src/Modules/*/Domain --include="*.cs" | grep -v "\[SensitiveData\]" | grep -v test
grep -rn "public.*decimal.*\(Amount\|Price\|Cost\|Value\|Fee\)" src/Modules/*/Domain --include="*.cs" | grep -v "\[SensitiveData\]" | grep -v test
```

---

## Phase 5: Domain Event Audit

For any new entities or behavioral methods:

- [ ] Factory methods raise creation events via `Raise()`
- [ ] State-changing methods raise appropriate domain events
- [ ] Domain events that cross modules have corresponding integration event handlers
- [ ] Integration event handlers map entity Id correctly

---

## When to Run

- **Full pipeline (1-5):** Before committing feature work
- **Phases 1-2 only:** After refactoring or renaming
- **Phase 4 only:** During code review

---

## Checklist

- [ ] Dedicated host project exists at `src/Api/Host.{Module}/` with Program.cs, Dockerfile, launchSettings.json, and appsettings per environment
- [ ] `dotnet build` — zero errors
- [ ] Domain tests pass
- [ ] Application tests pass
- [ ] Integration tests pass (if available)
- [ ] No `Guid.NewGuid()` in production code — must be `Guid.CreateVersion7()`
- [ ] No `.Ignore(DomainEvents)` in EF configurations
- [ ] No `DateTime.UtcNow` in handlers or domain entity methods — handlers always pass a resolved datetime via `_dateTimeProvider.UtcNow`, never null or a domain fallback
- [ ] No braceless if statements
- [ ] Every endpoint has `.WithName()`
- [ ] All three Quartz jobs have `[DisallowConcurrentExecution]` (on base classes — inherited by derived jobs)
- [ ] Both `ProcessOutboxJob` and `ProcessInboxJob` implement `Schema` — it is declared abstract in both base classes
- [ ] `[SensitiveData]` on all PII fields (names, addresses, phone, email) and financial fields (amounts, prices, costs)
- [ ] Domain events properly wired in factory and behavioral methods
