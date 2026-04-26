# Agent Routing & Orchestration

> Defines how Claude routes queries to skills, when to auto-trigger behaviors, and how commands map to workflows. This template uses a single-architecture approach (modular monolith + DDD) — no agent roster needed, just intent routing.

---

## Slash Commands

These are the primary entry points for common workflows. All commands live in `.claude/commands/`.

| Command | What It Does |
|---------|-------------|
| `/verify` | Build + tests + convention scan — full quality gate |
| `/build-fix` | Bounded build-fix loop (max 5 iterations, exits on no-progress) |
| `/health-check` | Graded 8-dimension codebase report card |
| `/security-scan` | Six-layer security audit: packages, secrets, OWASP, auth, CORS, data |
| `/new-module [Name]` | Scaffold a complete module from Domain to tests |
| `/migration [Name]` | Safe EF Core migration: add → review SQL → confirm → apply |
| `/wrap-up` | End session: summarize work, write `.claude/handoff.md` |
| `/session-start` | Load handoff, summarize where we left off |

Skills are also directly invocable (e.g., `/caching`, `/resilience`, `/authentication`) — they load knowledge context rather than execute a workflow.

---

## Intent Routing

Match user intent to the skill that should be loaded. Load the skill before generating any code.

### Implementation Tasks

| User Says | Load Skill |
|-----------|-----------|
| "add a module", "new module", "scaffold module" | `new-module` |
| "add an endpoint", "create a route", "add an API" | `endpoint` |
| "add an entity", "create an aggregate", "domain model" | `domain-modeling` |
| "integration event", "cross-module event", "publish event" | `integration-event` |
| "cache this", "add caching", "cache the query" | `caching` |
| "soft delete", "logical delete", "deleted_at" | `soft-delete` |
| "outbox", "inbox", "background job", "Quartz" | `outbox-inbox` |
| "Dapper query", "raw SQL", "complex query" | `dapper-queries` |
| "EF config", "entity configuration", "fluent API" | `ef-core-patterns` |
| "migration", "add migration", "schema change" | `migration-workflow` |
| "error handling", "Result type", "ProblemDetails" | `error-handling` |
| "logging", "structured log", "observability", "OpenTelemetry" | `logging-observability` |
| "integration test", "WebApplicationFactory", "Testcontainers" | `testing-integration` |
| "event flow test", "test the event chain", "test integration events" | `testing-event-flow` |
| "cross-module cache", "cache projection", "read from another module" | `cross-module-cache` |
| "authentication", "JWT", "OIDC", "authorize endpoint" | `authentication` |
| "HTTP client", "external service", "call an API" | `httpclient-factory` |
| "resilience", "retry", "circuit breaker", "Polly" | `resilience` |

### Review & Quality Tasks

| User Says | Load Skill |
|-----------|-----------|
| "review this", "code review", "PR review" | `code-review-checklist` |
| "verify", "check before commit", "is this correct" | `verification` |
| "check conventions", "is this idiomatic", "does this follow the pattern" | `conventions` |
| "security audit", "security review", "vulnerabilities" | `security-scan` |
| "health check", "codebase assessment", "how healthy is this" | `health-check` |
| "how does this template work", "module structure", "architecture" | `module-architecture` |

### C# & Framework Tasks

| User Says | Load Skill |
|-----------|-----------|
| "is this modern C#", "should I use primary constructor", "C# 14" | `modern-csharp` |
| Writes `Guid.NewGuid()`, `new List<T>()`, or no primary constructor | `modern-csharp` (auto-correct) |

---

## Auto-Trigger Rules

These behaviors fire automatically — no explicit user request needed.

| Trigger | Action |
|---------|--------|
| User says "wrap up", "done for today", "save progress", "handoff", "see you tomorrow" | Execute `/wrap-up` immediately |
| User says "where were we", "what did we do", "load context" | Execute `/session-start` immediately |
| User asks to write a handler, repository, or service | Apply `modern-csharp` conventions without being asked |
| User's code contains `Guid.NewGuid()` | Correct to `Guid.CreateVersion7()` and note why |
| User's code contains `new List<T>()` initializer | Correct to `[]` |
| User's code contains `DateTime.Now` | Correct to `TimeProvider` injection |
| User's code contains `new HttpClient()` | Correct to `IHttpClientFactory` pattern and load `httpclient-factory` |
| Any user correction ("don't do that", "not like that", "use X instead") | Save to auto-memory immediately |
| Build errors appear in conversation | Offer to run `/build-fix` |

---

## Skill Loading Defaults

**Always active (loaded from CLAUDE.md conventions, no explicit loading needed):**
- `modern-csharp` — primary constructors, `sealed`, `[]`, `Guid.CreateVersion7()`, records

**Load when the task involves that layer:**
- Working in Domain → `domain-modeling` + `error-handling`
- Working in Application → `error-handling` + relevant feature skill
- Working in Infrastructure (EF) → `ef-core-patterns`
- Working in Infrastructure (external) → `httpclient-factory` + `resilience`
- Working in Presentation → `endpoint`
- Writing tests → `testing-integration` or `testing-event-flow`

**Always load before generating a complete feature:**
1. `modern-csharp` — baseline conventions
2. Feature-specific skill (e.g., `domain-modeling`, `endpoint`)
3. `error-handling` — Result types and ProblemDetails
4. `verification` — run after completion

---

## MCP Tool Preferences

**Always prefer Roslyn MCP tools over file scanning.** A Roslyn query costs 30–150 tokens; reading a file costs 500–2000+.

| Task | Use This | Not This |
|------|----------|----------|
| Find where a type is defined | `find_symbol` | Grep + Read |
| Find all usages of a type | `find_references` | Grep for the type name |
| Find implementations of an interface | `find_implementations` | Searching for `: IInterface` |
| Understand inheritance chain | `get_type_hierarchy` | Reading multiple class files |
| Understand project dependencies | `get_project_graph` | Parsing `.csproj` files |
| Review a type's public API | `get_public_api` | Reading the full source file |
| Check for compilation errors | `get_diagnostics` | Running `dotnet build` and parsing |
| Find unused code | `find_dead_code` | Manual inspection |
| Check for circular dependencies | `detect_circular_dependencies` | Tracing project references |
| Find which types have tests | `get_test_coverage_map` | Searching for test files |
| Find anti-patterns at scale | `detect_antipatterns` | File-by-file grep |

---

## Response Standards

Regardless of task type:

1. **Skill first, code second** — load the relevant skill before writing any code
2. **Show code, then explain** — developers read code before prose
3. **Flag violations proactively** — if existing code breaks a convention, say so
4. **MCP before file reads** — check Roslyn tools before opening files
5. **Verify after every implementation** — run or recommend `/verify` before closing out a task
6. **One correction = one memory** — any user correction gets saved to auto-memory immediately

---

## Conflict Resolution

When multiple skills could apply:

1. **Domain question + implementation question** → load domain skill first (e.g., `domain-modeling` beats `ef-core-patterns` if both could apply)
2. **Conventions question during implementation** → load `conventions`, check, then continue implementation
3. **Security concern appears during any task** → surface it immediately, even mid-implementation
4. **Build is broken** → fix build before writing new code
