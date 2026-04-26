---
description: Run the full verification pipeline — build, tests, and convention checks
allowed-tools: Bash, Read, Grep
---

Load the `verification` skill and execute the full pipeline now against the current working directory.

Run these steps in order and stop at the first critical failure:

1. **Build** — `dotnet build --no-incremental` — report error count and any warnings
2. **Tests** — `dotnet test` — report pass/fail counts and any failures with details
3. **Convention check** — scan for: `Guid.NewGuid()`, `DateTime.Now`, `new HttpClient()`, `new List<T>()` where `[]` should be used, missing `sealed` on handler/repository implementations, public constructors on entities
4. **Dead code check** — call `find_dead_code` via Roslyn MCP if available

Report results as a checklist. If anything fails, show the specific errors and what file/line to fix.

Current git status for context:
!`git status --short`
