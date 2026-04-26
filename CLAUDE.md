# Modular Monolith Template

.NET 10 modular monolith with DDD, CQRS, and clean architecture. Two sample modules (SampleOrders, SampleSales) demonstrate every pattern.

## Architecture

```
src/
├── Common/                          # Shared infrastructure (Domain, Application, Infrastructure, Presentation)
├── Modules/
│   ├── SampleOrders/                # Orders + Customers module
│   │   ├── Domain/                  # Entities, value objects, events, repository interfaces
│   │   ├── Application/             # Commands, queries, handlers, validators
│   │   ├── Infrastructure/          # EF Core, repositories, module registration
│   │   ├── Presentation/            # Endpoints, integration event handlers
│   │   ├── IntegrationEvents/       # Cross-module event contracts
│   │   └── test/                    # Domain.Tests, Application.Tests
│   └── SampleSales/                 # Products + Catalogs module (same structure)
└── Api/
    ├── Host/                        # Combined API (all modules)
    ├── Host.SampleOrders/           # Per-module API host
    ├── Host.SampleSales/            # Per-module API host
    └── Shared/                      # OpenAPI, versioning, middleware
```

**Layer dependencies:** Domain → Application → Infrastructure/Presentation → API

**Cross-module communication:** Integration events ONLY. Modules never reference each other's Domain/Application layers. Cache projections store local read copies of other modules' data.

## Critical Conventions

### Code Style
- **Always use curly braces** on if/else — even single-line returns. No exceptions.
- `sealed class` for all entities and handlers
- Primary constructors for handlers and repositories

### Identity
- `Guid Id` — all entities use `Guid.CreateVersion7()` as their primary key
- Commands return `Guid` (the entity Id)
- Integration events use `Guid {EntityName}Id` (e.g., `CustomerId`, `ProductId`)
- Cache entities use `Guid Ref{EntityName}Id` (e.g., `RefProductId`, `RefOrderId`)

### Entity Patterns
- Aggregate roots: `sealed class {Entity} : SoftDeletableEntity, IAggregateRoot`
- Child entities: `sealed class {Child} : Entity`
- Factory methods return `Result<{Entity}>` with validation — never public constructors
- Behavioral methods return `Result` / `Result<T>` — never throw exceptions
- Domain events raised via `Raise(new {Event}())` in factory and behavioral methods
- Repositories throw `EntityNotFoundException(error)` when `GetByIdAsync` finds null. The `ExceptionHandlingPipelineBehavior` catches it and converts to `Result.Failure`. Handlers do not need null checks after repository calls.

### Error Patterns
- Error codes: `{Entities}.{ErrorName}` (plural prefix, e.g., `Orders.NotFound`)
- Static fields for fixed errors: `public static readonly Error NameEmpty = Error.Validation(...)`
- Static methods for parameterized errors: `public static Error NotFound(Guid id) => Error.NotFound(...)`

### Naming
- Columns: `snake_case` (e.g., `id`, `ref_product_id`)
- Indexes: `ix_{table}_{column}`
- Cache tables: `{entity}_cache` in `Schemas.Cache`
- Endpoints: unique handler method names (e.g., `GetOrderByIdAsync`, not `HandleAsync`)

### Endpoints
- Method signature: `MapEndpoint(RouteGroupBuilder group)` — NOT `IEndpointRouteBuilder`
- Routes are relative to the group (e.g., `"/{orderId:guid}"`, NOT `"/api/v1/orders/{orderId}"`)
- **Every endpoint MUST have `.WithName("UniqueOperationId")`** for Swagger
- **Every endpoint MUST have `.MapToApiVersion(new ApiVersion(1, 0))`**
- Result matching: `result.Match(ApiResponse.Ok, ApiResponse.Problem)` for queries
- Result matching: `result.Match(() => ApiResponse.Success(), ApiResponse.Problem)` for void commands
- Result matching: `result.Match(id => ApiResponse.Created(...), ApiResponse.Problem)` for create commands

### EF Core / Persistence
- JSONB details use `VersionedJsonConverter<T>` — NEVER `OwnsOne` / `ToJson` for JSONB
- Value objects stored as flat columns (e.g., `Money`) use `OwnsOne` — this is correct and expected
- Details classes implement `IVersionedDetails` with `SchemaVersion` + `[JsonExtensionData] ExtensionData`
- All entities use `Guid Id` with `Guid.CreateVersion7()` — configure with `ValueGeneratedNever()` in EF
- Cache entities (`ICacheProjection` without `Entity` base) also use `Guid Id` with `ValueGeneratedNever()`
- `DomainEvents` does NOT need `.Ignore()` — EF skips it automatically
- `[SensitiveData]` attribute auto-encrypts with AES-256-GCM via EF value converter
- **ENCRYPTION_KEY env var required** for migrations: `export ENCRYPTION_KEY="MTIzNDU2Nzg5MDEyMzQ1Njc4OTAxMjM0NTY3ODkwMTI="`

### Testing
- Every aggregate: domain tests (create, update, validation, events) + application tests (handler, validator)
- Domain tests: direct entity calls, `Result` assertions, `ClearDomainEvents()` before behavioral tests
- Application tests: NSubstitute mocks for repository + UnitOfWork, verify `Received()`/`DidNotReceive()`
- Validator tests: FluentValidation `TestValidate()` + `ShouldHaveValidationErrorFor()`

### Git Workflow
- Commit prefixes: `feat:` (new feature), `fix:` (bug fix), `refactor:` (no behavior change), `test:` (tests only), `docs:` (docs only), `chore:` (tooling/config)
- Branch naming: `feature/`, `fix/`, `refactor/` prefix (e.g., `feature/order-export`, `fix/duplicate-payment`)
- Commit body explains **why**, not what — the diff shows what changed
- One logical change per commit — a feature and its tests belong together
- Never force-push to main/master
- Run `/verify` before creating a PR

### Package Policy
- **Never hardcode package versions from memory** — training data contains stale versions
- Use `dotnet add package <name>` without `--version` to pull latest stable
- **MediatR is locked at v12.x** — v13+ is commercial; do not upgrade
- `Microsoft.*` packages targeting .NET 10 use 10.x versions
- Install the pre-commit anti-pattern hook: `cp .claude/hooks/pre-commit-antipattern.sh .git/hooks/pre-commit && chmod +x .git/hooks/pre-commit`

## Skills Reference

Use these skills by name when performing the corresponding task:

| Task | Skill |
|------|-------|
| Add a new module | `new-module` |
| Add an endpoint | `endpoint` |
| Add a domain entity | `domain-modeling` |
| Add an integration event | `integration-event` |
| Add a cross-module cache | `cross-module-cache` |
| Implement soft delete | `soft-delete` |
| Add outbox/inbox jobs | `outbox-inbox` |
| Write Dapper queries | `dapper-queries` |
| Write EF configuration | `ef-core-patterns` |
| Generate/apply migrations | `migration-workflow` |
| Add error handling | `error-handling` |
| Add logging | `logging-observability` |
| Add integration tests | `testing-integration` |
| Add event flow tests | `testing-event-flow` |
| Review code | `code-review-checklist` |
| Verify before commit | `verification` |
| Check conventions | `conventions` |
| Understand module structure | `module-architecture` |
| Write modern C# (C# 12/13 idioms) | `modern-csharp` |
| Add caching to a query handler | `caching` |
| Add resilience to an external call | `resilience` |
| Configure authentication / authorization | `authentication` |
| Call an external HTTP service | `httpclient-factory` |
| Run a security audit | `security-scan` |
| Assess codebase quality | `health-check` |
| Start or end a work session | `session-management` |
| Fix build errors or failing tests iteratively | `autonomous-loops` |

**After completing any implementation, always invoke the `verification` skill before committing.** This runs build, tests, and convention checks.

## Knowledge Base

Reference documents in `.claude/knowledge/` — load when the topic is relevant:

| Document | When to Read |
|----------|-------------|
| `package-recommendations.md` | Adding a new NuGet dependency — check here first |
| `adr-result-over-exceptions.md` | Questions about why Result pattern is used over exceptions |
| `adr-ef-core-with-dapper.md` | Questions about when to use EF Core vs. Dapper |
| `common-antipatterns.md` | Code review, before committing, or when something feels wrong |
| `roslyn-navigator.md` | Full reference for all 15 MCP tools with examples from this codebase |

## MCP Tools (Roslyn Navigator)

Install once per machine: `dotnet tool install -g CWM.RoslynNavigator`

The `.mcp.json` at the repo root registers it automatically. **Full tool reference: `.claude/knowledge/roslyn-navigator.md`**

**Always prefer MCP over file reads.** A Roslyn query costs 30–150 tokens; reading a file costs 500–2000+.

| Tool | Use When |
|------|----------|
| `find_symbol` | Locating a type, method, or property definition |
| `find_references` | Finding all usages of a symbol across the solution |
| `find_implementations` | What implements `ICommandHandler`, `IEndpoint`, `ICacheProjection`? |
| `find_callers` | Who calls `Order.Create`, `IUnitOfWork.SaveChangesAsync`? |
| `find_overrides` | Overrides of a base class method |
| `find_dead_code` | Unused types and methods — verify before removing |
| `get_type_hierarchy` | Entity inheritance chain (`Order` → `SoftDeletableEntity` → `Entity`) |
| `get_public_api` | A type's public surface without reading the file |
| `get_symbol_detail` | Full signature, parameters, return type, XML docs |
| `get_project_graph` | Module dependency map — verify no cross-module violations |
| `get_dependency_graph` | Full call chain for a method |
| `get_diagnostics` | Compiler warnings/errors without running `dotnet build` |
| `get_test_coverage_map` | Which handlers and entities have test classes |
| `detect_antipatterns` | `DateTime.Now`, `Guid.NewGuid()`, missing `CancellationToken`, sync-over-async |
| `detect_circular_dependencies` | Module boundary violations at project or type level |

## DbContexts

| Module | DbContext | Schema |
|--------|-----------|--------|
| SampleOrders | `OrdersDbContext` | `orders` |
| SampleSales | `SampleDbContext` | `sample` |

## Don't

- Don't use `OwnsOne` / `ToJson` for JSONB columns — use `VersionedJsonConverter<T>`. (`OwnsOne` IS correct for value objects stored as flat columns like `Money`)
- Don't throw exceptions for business rule violations — use `Result.Failure()`
- Don't reference another module's Domain/Application layer — use integration events
- Don't skip `.WithName()` on endpoints
- Don't run destructive git commands without user confirmation
- Don't omit curly braces on if/else statements
- Don't use `IAggregateRoot` on cache entities — use `ICacheProjection`
- Don't put cache writer interfaces in Presentation — they belong in Domain
- Don't use `Guid.NewGuid()` — use `Guid.CreateVersion7()` everywhere
- Don't omit `.Include()` for navigation properties in repository queries — child collections will be empty
