---
name: autonomous-loops
description: Use when iterating to fix build errors, failing tests, or scaffold a complete feature — defines bounded loops with hard exits and no-progress detection
---

# Autonomous Loops

## Concept

When fixing build errors or tests, Claude can loop — but every loop must be bounded, must report progress each iteration, and must exit the moment it stops making progress. Unbounded silent loops waste tokens and produce worse results than a single focused attempt.

---

## Core Rules

1. **Hard iteration cap** — default 5, maximum 10. Never loop forever.
2. **Progress-or-exit** — if iteration N has the same error count as iteration N-1, declare STUCK and stop.
3. **Transparency** — report what changed and what remains after every iteration.
4. **Regression exit** — if an iteration introduces *more* errors than it fixes, stop immediately.
5. **User interruption** — any user message during a loop halts it immediately.

---

## Build-Fix Loop

Use when `dotnet build` is failing.

```
LOOP START: Build-Fix (max 5 iterations)
Goal: dotnet build exits with 0 errors

Iteration 1:
  - Run: dotnet build
  - Count: {N} errors, {M} warnings
  - Categorize errors (missing using, type mismatch, unknown method, etc.)
  - Fix highest-impact errors first (errors that cascade cause many children)
  - Report: "Fixed {X} errors. {Y} remain."

Iteration 2+:
  - Re-run dotnet build
  - If error count unchanged → STUCK — stop and explain what's blocking
  - If error count increased → REGRESSION — stop and revert last change
  - Otherwise continue

EXIT CONDITIONS:
  - Build succeeds (0 errors) → DONE
  - Same error count two iterations in a row → STUCK
  - More errors than previous iteration → REGRESSION
  - Reached iteration cap → NEEDS HUMAN
```

**Error categorization:**
| Category | Example | Approach |
|----------|---------|----------|
| Missing using | `The type 'Result' could not be found` | Add correct using |
| Type mismatch | `Cannot convert Task<Result> to Result` | Check async/await usage |
| Unknown member | `ICacheService does not contain GetAsync` | Check interface definition |
| Circular reference | Project reference cycle | Restructure, don't suppress |
| API change | Method signature changed | Update callsite, not definition |

---

## Test-Fix Loop

Use when tests are failing.

```
LOOP START: Test-Fix (max 5 iterations)
Goal: dotnet test exits with 0 failures

Before looping — diagnose root cause:
  - Read the failing test
  - Read the production code it tests
  - Determine: is the bug in the test or the production code?
  - Fix the right target — never weaken assertions to make tests pass

Iteration 1:
  - Run: dotnet test --filter "FailingTestClass"
  - For each failure: read test → read production code → fix production code
  - Report: "Fixed {X} tests. {Y} still failing."

EXIT CONDITIONS (same as build-fix loop)
```

**Never fix tests by:**
- Removing assertions
- Changing expected values to match wrong output
- Marking tests as `[Skip]`

---

## Scaffold Loop

Use when generating a complete feature (command + handler + validator + endpoint + tests).

```
LOOP START: Scaffold
Phase 1 — Generate source:
  - Command, query, handler, validator, endpoint, EF config
  - Run build-fix loop (max 3 iterations) → must pass before Phase 2

Phase 2 — Generate tests:
  - Domain tests (if new aggregate)
  - Application tests (handler + validator)
  - Run test-fix loop (max 3 iterations) → must pass before declaring done

Phase 3 — Verify:
  - Run verification skill
  - Report completion with file list
```

---

## Status Reporting Format

After each iteration, report in this format:

```
Build-Fix Loop — Iteration 2/5
Before: 8 errors
Fixed:  - Missing using for Result type (3 errors)
         - Wrong return type in CreateOrderCommandHandler (2 errors)
After:  3 errors
Remaining:
  - OrderRepository.GetByIdAsync return type mismatch (1 error)
  - FluentValidation validator not found (2 errors)
```

---

## Emergency Exits

Stop the loop immediately (do not attempt another iteration) when:

- **Regression** — iteration introduced more errors than it fixed
- **Critical error** — corrupted project file, missing SDK, assembly load failure
- **Cascading failures** — fixing one error caused 5+ new errors in unrelated files
- **Test infrastructure failure** — the test runner itself is broken, not the tests

When stopping, report exactly what state was reached and what the user needs to do next.

---

## Anti-Patterns

- **Deleting code to make errors disappear** — never remove the thing that's broken; fix the underlying issue
- **Weakening assertions** — never change `Assert.Equal(expected, actual)` to pass with wrong output
- **Silent loops** — every iteration must produce a visible status update
- **Ignoring no-progress signals** — if stuck, stop and explain; don't retry the same fix
- **Over-large iteration budgets** — if 5 iterations haven't solved it, the problem needs human judgment

---

## Checklist

- [ ] Iteration cap set (default 5, cap 10)
- [ ] Progress check after each iteration — same count = STUCK
- [ ] Regression check — more errors = stop and revert
- [ ] Status report after every iteration (before/fixed/after/remaining)
- [ ] Root cause diagnosed before loop starts (not during)
- [ ] Tests fixed in production code, not by weakening assertions
- [ ] User notified if loop exits without success (STUCK/REGRESSION/NEEDS HUMAN)
