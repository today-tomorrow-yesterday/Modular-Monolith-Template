# Skills

Skills are domain-expertise documents that Claude loads before performing a specific task. Each skill encodes the correct patterns, anti-patterns, decision rules, and code examples for one area of this codebase — so Claude doesn't re-derive conventions from scratch every time.

Skills live at `.claude/skills/<name>/SKILL.md`. They are invoked by name in the Claude Code prompt (e.g., `/domain-modeling`) or loaded automatically by AGENTS.md when Claude detects relevant intent.

---

## How Skills Work

When you type `/skill-name`, Claude Code loads the corresponding `SKILL.md` into context before responding. This gives Claude the exact conventions, code patterns, and anti-patterns for that task without you having to explain them.

You can also invoke skills inline: *"using the `caching` skill, add cache-aside to the GetProductQuery handler."*

---

## Skill Index

### Architecture & Module Structure

#### `module-architecture`
Complete reference for the modular monolith structure — how modules are organized, what belongs in each layer (Domain, Application, Infrastructure, Presentation), how modules communicate via integration events, and the boundaries that must never be crossed (no cross-module Domain/Application references).

#### `new-module`
Step-by-step scaffold guide for adding a new module. Covers the exact folder structure, required files, naming conventions, DbContext setup, module registration in the host, and how to wire up the first endpoint. Use this — don't scaffold by hand.

#### `conventions`
A checklist of all project-specific conventions: primary constructor patterns, sealed classes, Guid.CreateVersion7(), snake_case columns, integration event naming, cache entity patterns, and more. Use during code review or before committing.

---

### Domain Layer

#### `domain-modeling`
Patterns for building aggregates, child entities, value objects, and domain events. Covers the `sealed class : SoftDeletableEntity, IAggregateRoot` pattern, private constructors with static `Result<T> Create(...)` factories, domain events raised via `Raise()`, and behavioral methods returning `Result`. Includes worked examples from `SampleOrders`.

#### `error-handling`
Error definition and propagation patterns. Covers the `{Entities}.{ErrorName}` error code convention, static fields for fixed errors, static methods for parameterized errors (e.g., `Orders.NotFound(id)`), and how `ExceptionHandlingPipelineBehavior` converts `EntityNotFoundException` to `Result.Failure` automatically. No null checks needed in handlers after `GetByIdAsync`.

#### `soft-delete`
Implementing soft delete on aggregates: the `DeletedAt` column, `IAuditableEntity`, global EF query filter (`DeletedAt IS NULL`), and the Dapper gotcha (global filters don't apply — add `AND deleted_at IS NULL` manually).

#### `integration-event`
Cross-module event contracts: defining `IntegrationEvent` records in the module's `IntegrationEvents/` project, publishing via `IEventBus`, subscribing via `IIntegrationEventHandler<T>`, and the inbox/outbox pattern for reliability. Covers naming: `{Entity}{Action}IntegrationEvent`.

---

### Application Layer

#### `endpoint`
Minimal API endpoint patterns for this template. Covers `MapEndpoint(RouteGroupBuilder group)` signature, relative routes, required `.WithName()` for OpenAPI, `.MapToApiVersion(new ApiVersion(1, 0))`, and the three `result.Match(...)` patterns (query, void command, create command).

#### `migration-workflow`
Safe EF Core migration workflow: `dotnet ef migrations add`, reviewing the generated SQL for destructive operations and missing indexes, confirming before applying, and `dotnet ef database update`. Also covers the `ENCRYPTION_KEY` env var required when `[SensitiveData]` attributes are present.

#### `caching`
Cache-aside pattern using `ICacheService` (the template's abstraction over `IDistributedCache`). Covers key convention `{module}:{entity}:{id}`, reading from cache before hitting the DB in query handlers, invalidating in command handlers, and what NOT to use (HybridCache is not wired up in this template).

#### `dapper-queries`
Patterns for Dapper complex reads: when to use Dapper vs. EF Core, registering `IDbConnection` to share the EF Core connection, writing raw SQL with snake_case columns, and the critical soft-delete reminder (`AND deleted_at IS NULL` must be added manually — global filters don't apply).

#### `outbox-inbox`
Reliable event publishing and processing via Quartz.NET. Covers the outbox pattern (events written to DB before being published), inbox pattern (deduplication of received events), job registration, and retry behavior.

---

### Infrastructure & Persistence

#### `ef-core-patterns`
Complete EF Core configuration reference for this template: `IEntityTypeConfiguration<T>` pattern, `ValueGeneratedNever()` for Guid PKs, `VersionedJsonConverter<T>` for JSONB (never `OwnsOne`/`ToJson` for JSONB), `OwnsOne` for value objects stored as flat columns (like `Money`), soft-delete global query filter, `AsNoTracking()` on all read-only queries, and `[SensitiveData]` auto-encryption.

#### `cross-module-cache`
Patterns for reading another module's data without violating module boundaries. Covers the `ICacheProjection` pattern, `{Entity}_cache` tables in `Schemas.Cache`, `Ref{Entity}Id` foreign key convention, and keeping cache projections updated via integration event handlers.

---

### Cross-Cutting Concerns

#### `modern-csharp`
C# 12–14 patterns enforced in this template. Covers primary constructors, collection expressions (`[]` not `new List<T>()`), `required` members, list patterns (`[first, .. rest]`), the `field` keyword (C# 14) for auto backing field access, `readonly record struct` for stack-allocated value objects, property pattern matching on Result (`is { IsSuccess: true, Value: var x }`), and the decision table for when to use each feature. Enforces `Guid.CreateVersion7()` exclusively.

#### `resilience`
Polly v8 resilience patterns using the decorator approach. Covers `ResiliencePipelineBuilder` with the recommended pipeline order (total timeout → retry → circuit breaker → attempt timeout), wrapping `IEventBus` via `ResilientEventBusWrapper`, and when to add resilience vs. letting failures propagate naturally.

#### `authentication`
JWT Bearer authentication and permission-based authorization. Covers `AuthenticationOptions` configuration, `JwtBearerConfigureOptions`, `PermissionAuthorizationPolicyProvider`, `DefaultPermissionService` (the stub to replace with your identity provider), reading claims in handlers, and `CustomClaimsTransformation`.

#### `httpclient-factory`
Typed HTTP client patterns. Covers registering via `services.AddHttpClient<ITypedClient, TypedClient>()`, `AddStandardResilienceHandler()` for built-in retry/circuit breaker, `DelegatingHandler` for auth token forwarding and correlation IDs, and mapping HTTP errors to `Result<T>`.

#### `logging-observability`
Structured logging patterns with Serilog and OpenTelemetry. Covers message templates with named properties (never string interpolation), log levels by scenario, correlation ID enrichment, span attributes, and what must never be logged (PII, tokens, connection strings).

---

### Testing

#### `testing-integration`
Integration test patterns using `WebApplicationFactory`. Covers test project setup, seeding test data, making HTTP calls, asserting database state with EF Core, and using Respawn for database cleanup between tests.

#### `testing-event-flow`
End-to-end event chain tests: verifying that a command triggers a domain event, which raises an integration event, which is handled by a subscriber in another module. Tests the full cross-module communication path.

---

### Workflow & Quality

#### `verification`
Pre-commit quality gate: build + tests + convention scan. Checks for `Guid.NewGuid()`, missing curly braces, missing `.WithName()` on endpoints, `OwnsOne`/`ToJson` on JSONB columns, and other project-specific anti-patterns. Always run before committing.

#### `code-review-checklist`
Structured 6-dimension review: Correctness, Security, Performance, Maintainability, Testing, and Conventions. Includes a checklist of things to check in each dimension and links to the relevant knowledge documents.

#### `security-scan`
Six-layer security audit: vulnerable packages, hardcoded secrets, OWASP Top 10, auth/authz configuration, CORS and security headers, and sensitive data handling. Produces a severity-rated findings list.

#### `health-check`
8-dimension codebase report card using Roslyn MCP tools. Each dimension is scored Green/Yellow/Red with specific findings. Useful for sprint reviews, pre-release audits, or assessing an inherited codebase.

#### `session-management`
Session start and end protocols. Covers reading `.claude/handoff.md` at the start of a session, writing a new handoff at the end, and what context to capture in the handoff (in-progress items, decisions made, things to watch out for).

#### `autonomous-loops`
Bounded build-fix and test-fix loops. Covers the iteration protocol (max 5 iterations), progress detection (exit if no errors were resolved between iterations), regression detection (exit if new failures appear), and when to escalate to the user instead of continuing.

---

## Adding New Skills

Create `.claude/skills/<skill-name>/SKILL.md` with this frontmatter and structure:

```markdown
---
name: skill-name
description: One sentence describing what this skill covers
---

## Core Principles
[What this skill encodes and why]

## Patterns
[Step-by-step patterns with code examples]

## Anti-Patterns
[What NOT to do and why]

## Decision Guide
[When to use this vs. alternatives]

## Checklist
[Verification steps before finishing]
```

Then add a row to the Skills Reference table in `CLAUDE.md` so Claude knows when to load it.
