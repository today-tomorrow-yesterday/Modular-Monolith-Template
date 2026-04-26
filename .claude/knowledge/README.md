# Knowledge

Reference documents that Claude loads on demand when a topic is relevant. Unlike skills (which encode step-by-step patterns for doing work), knowledge documents explain **why** decisions were made, **what** packages to use, and **what** mistakes to avoid.

Claude reads these when the subject comes up — you do not need to invoke them manually. The CLAUDE.md index tells Claude which document to load for which topic.

---

## Documents

### `adr-result-over-exceptions.md`

**Architecture Decision Record: Result pattern over exceptions**

Explains why this template uses `Result<T>` / `Result` return types for all expected failure paths instead of throwing exceptions.

**Covers:**
- The two categories of failure: expected (not found, validation) vs. unexpected (infrastructure crash)
- Why exceptions cost 100–1000x more than returning a value (stack trace capture)
- How `ExceptionHandlingPipelineBehavior` handles the `EntityNotFoundException` case so handlers don't need null checks
- Code examples contrasting the wrong approach (throw) vs. the right approach (Result.Failure)
- When exceptions are still appropriate (truly unexpected infrastructure failures)

**Load when:** Someone asks why we use Result instead of exceptions, or when reviewing code that throws for business rule violations.

---

### `adr-ef-core-with-dapper.md`

**Architecture Decision Record: EF Core for writes, Dapper for complex reads**

Explains the dual data-access strategy used in this template.

**Covers:**
- The boundary: EF Core owns creates/updates/deletes and simple LINQ reads; Dapper owns CTEs, window functions, aggregations, and cross-module joins
- Full code examples for both patterns (EF query with `.AsNoTracking().Select()`, Dapper with raw SQL)
- How `IDbConnection` is registered to share the EF Core connection (same transaction context)
- All 9 EF Core conventions enforced in this template (snake_case columns, `ValueGeneratedNever()`, `VersionedJsonConverter<T>`, soft-delete global query filter, etc.)
- The soft-delete gotcha for Dapper: global query filters don't apply — you must add `AND deleted_at IS NULL` manually

**Load when:** Choosing between EF Core and Dapper for a query, adding a new read model, or reviewing a query handler.

---

### `common-antipatterns.md`

**15 anti-patterns with explanations and correct alternatives**

The most common mistakes made in .NET codebases of this style, each with a wrong example, a correct example, and the reason the wrong approach causes problems.

**Anti-patterns covered:**
1. `Guid.NewGuid()` instead of `Guid.CreateVersion7()` — random GUIDs hurt index performance
2. `async void` — exceptions are swallowed and crash the process
3. `.Result` / `.Wait()` sync-over-async — deadlocks in ASP.NET Core
4. `new HttpClient()` direct construction — socket exhaustion
5. `DateTime.Now` / `DateTime.UtcNow` directly — not testable, use TimeProvider
6. Throwing exceptions for expected domain failures — expensive, hides control flow
7. Catching `System.Exception` broadly — swallows bugs
8. Service locator pattern — hidden dependencies, untestable
9. String interpolation in log messages — breaks structured logging, allocates eagerly
10. EF Core without `AsNoTracking()` on read queries — unnecessary change tracker overhead
11. Registering scoped services in singletons — stale state across requests
12. Missing `CancellationToken` propagation — resources consumed after client disconnects
13. Missing `.Include()` for navigation properties — child collections are empty (lazy loading is disabled)
14. Public constructors on domain entities — bypass validation and skip domain events
15. `new List<T>()` instead of `[]` — old-style, pre-C#-12

**Load when:** Reviewing code before committing, doing a PR review, or when something feels wrong but you can't articulate why.

---

### `package-recommendations.md`

**Approved NuGet packages for this template with rationale**

A curated list of every package in the template, explaining what it does, why it was chosen over alternatives, and when NOT to use it.

**Key entries:**
- **MediatR v12** — locked at v12.x; v13+ is commercial and cannot be upgraded without a license
- **FluentValidation** — validation in Application layer; validators are registered automatically
- **Polly v8** — resilience via `ResiliencePipelineBuilder`; use the decorator pattern, not the pipeline directly in handlers
- **ICacheService** — the template's caching abstraction over `IDistributedCache`; do NOT use HybridCache (not wired up)
- **Newtonsoft.Json** — present only for `VersionedJsonConverter<T>`; do not use for general serialization (System.Text.Json everywhere else)
- **Quartz.NET** — outbox/inbox background jobs and scheduled tasks
- **Swashbuckle + Scalar** — OpenAPI generation and the Scalar UI
- **EFCore.NamingConventions** — enforces snake_case columns globally (no data annotations needed)
- **Respawn** — database cleanup between integration tests (no Testcontainers in this template)
- Packages explicitly NOT in this template and why (e.g., MassTransit, Wolverine, HybridCache, Testcontainers)

**Load when:** Adding a new NuGet dependency — check here before installing anything.

---

### `roslyn-navigator.md`

**Full reference for all 15 Roslyn MCP tools**

The Roslyn Navigator MCP server provides semantic .NET code intelligence directly in Claude Code. A Roslyn tool call costs 30–150 tokens; reading a file costs 500–2,000+. This document is the complete reference for when and how to use each tool.

**Tools documented:**

| Tool | Purpose |
|------|---------|
| `find_symbol` | Locate any type, method, or property definition |
| `find_references` | All usages of a symbol across the solution |
| `find_implementations` | Types implementing an interface or base class |
| `find_callers` | All callers of a specific method |
| `find_overrides` | Overrides of a virtual/abstract method |
| `find_dead_code` | Unused types, methods, and properties |
| `get_type_hierarchy` | Full inheritance chain and interface list |
| `get_public_api` | A type's public surface without reading the file |
| `get_symbol_detail` | Full signature, parameters, return type, XML docs |
| `get_project_graph` | Solution-level dependency map |
| `get_dependency_graph` | Full call chain for a method |
| `get_diagnostics` | Compiler warnings and errors |
| `get_test_coverage_map` | Which types have corresponding test classes |
| `detect_antipatterns` | `DateTime.Now`, `Guid.NewGuid()`, missing tokens, sync-over-async |
| `detect_circular_dependencies` | Module boundary violations |

**Also covers:**
- Token cost table comparing MCP vs file reads
- Known false positives for `find_dead_code` (EF config classes, integration event handlers, `[SensitiveData]`)
- Decision guide: when to use a tool vs. read the file
- Practical workflow recipes (before changing an interface, before renaming a type, health check flows)

**Load when:** Starting any task that involves finding code, checking usage, or verifying architecture.

---

## Adding New Documents

Add the `.md` file to this folder, then add a row to the Knowledge Base table in `CLAUDE.md` so Claude knows when to load it.

```markdown
| `your-new-doc.md` | Brief description of when to load this document |
```
