---
name: health-check
description: Use to assess the overall quality of the codebase — runs MCP tools across 8 dimensions and produces a graded report card with an improvement roadmap
---

# Health Check

## Concept

A graded codebase assessment across eight quality dimensions using Roslyn MCP tools. Every grade requires tool output — no subjective judgment. Run at natural breakpoints: before a major feature, before a release, or when onboarding to the codebase.

---

## The 8 Dimensions

| # | Dimension | Grade A | Grade F |
|---|-----------|---------|---------|
| 1 | Build Health | 0 errors, 0 warnings | Any errors or 30+ warnings |
| 2 | Code Quality | No antipatterns detected | >3 antipatterns per 1K lines |
| 3 | Architecture | Correct dependency direction, 0 circular deps | Multiple project-level cycles |
| 4 | Test Coverage | Every aggregate + handler has tests | <25% of public types covered |
| 5 | Dead Code | 0–2 unused symbols | 25+ unused symbols |
| 6 | API Surface | Minimal public surface | Everything public |
| 7 | Security | 0 critical findings | Critical vuln or hardcoded secret |
| 8 | Documentation | XML docs on public types | None or outdated |

---

## Step 1: Build Health

```bash
dotnet build --no-incremental 2>&1 | tail -20
```

Count errors and warnings. Record the exact numbers.

---

## Step 2: Code Quality — Anti-patterns

Run via Roslyn MCP:
```
detect_antipatterns(solution_path)
```

**Template-specific anti-patterns to flag:**
- `DateTime.Now` or `DateTime.UtcNow` (should use `TimeProvider`)
- `Guid.NewGuid()` (should use `Guid.CreateVersion7()`)
- Async methods missing `CancellationToken` parameter
- `new HttpClient()` direct construction
- `new List<T>()` where `[]` should be used
- Public constructors on entities (should be private with static factory)
- Missing `sealed` on handler/repository implementations

---

## Step 3: Architecture — Dependency Direction

```
get_project_graph(solution_path)
detect_circular_dependencies(solution_path)
```

**Expected dependency direction in this template:**
```
Domain ← Application ← Infrastructure ← Presentation ← Api
```

**Flag immediately:**
- Domain referencing Application or Infrastructure
- Application referencing Infrastructure or Presentation
- Cross-module direct references (modules must communicate via integration events only)
- Any circular dependency

---

## Step 4: Test Coverage

```
find_implementations(interface: "ICommandHandler")
find_implementations(interface: "IQueryHandler")
```

For each handler found, check whether a corresponding test file exists:
- Command handler → `{Handler}Tests.cs` in module's `Application.Tests`
- Query handler → `{Handler}Tests.cs` in module's `Application.Tests`
- Aggregate roots → domain tests covering Create, Update, validation, events

Coverage grade:
- **A**: Every aggregate + every handler has tests
- **B**: 90%+ coverage
- **C**: 75–89%
- **D**: 50–74%
- **F**: <50%

---

## Step 5: Dead Code

```
find_dead_code(solution_path)
```

Before marking symbols as dead:
- Check if used via reflection (DI registration, serialization, `typeof`)
- Check if it's a public API that could be consumed externally
- Check for string-based references (e.g., config section names, migration names)

---

## Step 6: API Surface

```
get_public_api(project: "ModularTemplate.Application")
get_public_api(project: "ModularTemplate.Domain")
```

Flag types that are `public` but should be `internal`:
- Handlers — should be `internal sealed`
- Repository implementations — should be `internal sealed`
- Infrastructure services — should be `internal sealed`
- Event handlers — should be `internal sealed`

The only things that should be `public`:
- Domain entities, value objects, errors
- Application commands, queries, responses
- Integration event contracts
- Module registration extension methods

---

## Step 7: Security

Run the `security-scan` skill. Record the count of Critical, High, Medium, Low findings.

Grade:
- **A**: Zero Critical, zero High
- **B**: Zero Critical, 1–2 High
- **C**: Zero Critical, 3+ High
- **F**: Any Critical finding or hardcoded secret

---

## Step 8: Documentation

```
get_public_api(project: "ModularTemplate.Application")
```

Count public types missing XML doc comments (`///`). Focus on:
- Integration event contracts (used by other teams/services)
- Module registration extension methods
- `AuthenticationOptions`, `CachingOptions`, and other config classes

---

## Report Card Format

```
╔══════════════════════════════════════════════════════╗
║           MODULAR TEMPLATE HEALTH REPORT             ║
╚══════════════════════════════════════════════════════╝

Dimension             Grade   Score   Finding
─────────────────────────────────────────────────────
Build Health          A       100     0 errors, 2 warnings
Code Quality          B        88     3 antipatterns found
Architecture          A       100     Correct direction, 0 cycles
Test Coverage         C        78     4 handlers missing tests
Dead Code             B        90     2 unused private methods
API Surface           B        85     6 internal types marked public
Security              A       100     0 critical findings
Documentation         D        60     12 public types undocumented
─────────────────────────────────────────────────────
OVERALL GPA           B        88/100
```

---

## Improvement Roadmap

After grading, produce a prioritized action list:

```
Priority 1 (This sprint):
  - Fix 4 handlers missing tests (Test Coverage → A)
  - Mark 6 infrastructure types as internal (API Surface → A)

Priority 2 (Next sprint):
  - Fix 3 antipatterns: 1x DateTime.Now, 2x Guid.NewGuid() (Code Quality → A)
  - Add XML docs to 12 public integration event types (Documentation → B)

Priority 3 (Backlog):
  - 2 unused private methods in OrderRepository (negligible)
```

---

## Checklist

- [ ] `dotnet build` run — error and warning count recorded
- [ ] `detect_antipatterns` run — violations counted and categorized
- [ ] `get_project_graph` confirms correct dependency direction
- [ ] `detect_circular_dependencies` returns zero cycles
- [ ] Handler coverage checked against implementation list
- [ ] `find_dead_code` run and false-positives verified
- [ ] `get_public_api` checked for incorrectly public types
- [ ] `security-scan` skill run — finding counts recorded
- [ ] Report card produced with GPA and prioritized roadmap
