---
description: Run a graded codebase health assessment across 8 dimensions and produce a report card
allowed-tools: Bash, Read, Grep, Glob
---

Load the `health-check` skill and run the full assessment now.

Execute all 8 dimensions in order:
1. Build Health — `dotnet build --no-incremental 2>&1 | tail -20`
2. Code Quality — `detect_antipatterns` via Roslyn MCP (or grep for known anti-patterns: `Guid.NewGuid`, `DateTime.Now`, `new HttpClient`)
3. Architecture — `get_project_graph` + `detect_circular_dependencies` via Roslyn MCP
4. Test Coverage — count handler implementations vs. test files
5. Dead Code — `find_dead_code` via Roslyn MCP
6. API Surface — check for incorrectly public types in handlers/repositories
7. Security — run the 6-layer security scan checklist
8. Documentation — check public integration event types for XML docs

Produce the full graded report card with GPA and prioritized improvement roadmap.

Current solution state:
!`dotnet build --no-incremental 2>&1 | grep -E "error|warning|Build succeeded|FAILED" | tail -5`
