# Roslyn Navigator — MCP Reference

> Token-efficient .NET codebase navigation. A Roslyn query costs 30–150 tokens. Reading a file costs 500–2000+.

## Setup

Already configured in this repo. One-time install per machine:

```bash
dotnet tool install -g CWM.RoslynNavigator
```

The `.mcp.json` at the repo root registers it automatically:

```json
{
  "mcpServers": {
    "cwm-roslyn-navigator": {
      "command": "cwm-roslyn-navigator"
    }
  }
}
```

Solution auto-discovery finds `Modular-Template.sln` / `.slnx` from the working directory. No path argument needed.

---

## The 15 Tools

### `find_symbol`

Find where a type, method, or property is defined. Use before reading any file.

```
find_symbol("IOrderRepository")
find_symbol("OrderErrors")
find_symbol("VersionedJsonConverter")
find_symbol("ICacheService")
find_symbol("ResilientEventBusWrapper")
```

**Instead of:** Glob + Read across `src/` hoping to find the right file.  
**Token saving:** ~1,500 tokens per file avoided.

---

### `find_references`

All usages of a symbol across the solution.

```
find_references("ICacheService")
find_references("OrderCreatedDomainEvent")
find_references("IPermissionService")
find_references("VersionedJsonConverter")
```

**Use when:** Checking blast radius before renaming, adding a new implementation, or understanding all callers of a domain event.  
**Instead of:** `grep -r "ICacheService" src/`  
**Token saving:** Grep + reading context in each file = thousands of tokens.

---

### `find_implementations`

Types that implement an interface or derive from a base class.

```
find_implementations("ICommandHandler")
find_implementations("IQueryHandler")
find_implementations("IEndpoint")
find_implementations("IIntegrationEventHandler")
find_implementations("SoftDeletableEntity")
find_implementations("ICacheProjection")
```

**Use when:** Finding all handlers before a pipeline behavior change, finding all endpoints before an auth change, finding all aggregates.  
**Instead of:** Searching for `: ICommandHandler` across all `.cs` files.

---

### `find_callers`

All methods that call a specific method.

```
find_callers("IOrderRepository.GetByIdAsync")
find_callers("ICacheService.RemoveAsync")
find_callers("IUnitOfWork.SaveChangesAsync")
find_callers("Order.Create")
find_callers("Order.Cancel")
```

**Use when:** Understanding who calls a domain factory or behavioral method before changing its signature.

---

### `find_overrides`

Overrides of a virtual or abstract method.

```
find_overrides("SoftDeletableEntity.Delete")
find_overrides("Entity.Raise")
```

**Use when:** Changing a base class method and needing to find all overriding implementations.

---

### `find_dead_code`

Unused types, methods, and properties across the solution.

```
find_dead_code()
find_dead_code(project: "ModularTemplate.SampleOrders.Infrastructure")
```

**Use when:** Running a cleanup pass before a release, or during `/health-check`. Always verify results — reflection-based registration and serialization can make code appear unused when it is not.

**Known false-positive patterns in this template:**
- Integration event handlers registered via convention scanning
- EF `IEntityTypeConfiguration<T>` classes (discovered by EF, not referenced in code)
- `[SensitiveData]` attribute usages (reflection-based)

---

### `get_type_hierarchy`

Inheritance chain, all interfaces implemented, and derived types.

```
get_type_hierarchy("Order")
get_type_hierarchy("SoftDeletableEntity")
get_type_hierarchy("Entity")
get_type_hierarchy("ICacheProjection")
```

**Use when:** Understanding the entity inheritance chain before adding a new base behavior, or understanding what a type inherits.

**Expected hierarchy for aggregates:**
```
Order
  → SoftDeletableEntity
    → AuditableEntity
      → Entity (Id, DomainEvents, Raise())
  implements IAggregateRoot
```

---

### `get_public_api`

All public members of a type without reading the full source file.

```
get_public_api("Order")
get_public_api("ICacheService")
get_public_api("IOrderRepository")
get_public_api("AuthenticationOptions")
get_public_api("OrderErrors")
```

**Use when:** Checking what methods an entity exposes before calling one, reviewing a repository's query methods, understanding the interface contract.  
**Instead of:** Reading the entire `.cs` file.  
**Token saving:** 80–90% reduction for large types.

---

### `get_symbol_detail`

Full signature, parameters, return type, and XML doc comments for a specific member.

```
get_symbol_detail("IOrderRepository.GetByIdAsync")
get_symbol_detail("Order.Create")
get_symbol_detail("ICacheService.SetAsync")
get_symbol_detail("Result.Failure")
```

**Use when:** You need exact parameter names and types before calling a method, or want to verify the return type.

---

### `get_project_graph`

Solution project dependency tree.

```
get_project_graph()
```

**Use when:** Verifying dependency direction is correct (Domain → Application → Infrastructure → Presentation → API), finding circular references before they become circular dependencies, or understanding which modules reference Common.

**Expected direction:**
```
ModularTemplate.Domain (no deps)
  ← ModularTemplate.Application
    ← ModularTemplate.Infrastructure
    ← ModularTemplate.Presentation
      ← ModularTemplate.Api.Host
```

Each module (`SampleOrders`, `SampleSales`) follows the same internal pattern.

---

### `get_dependency_graph`

Call dependency graph for a specific method — what it calls and what calls it.

```
get_dependency_graph("CreateOrderCommandHandler.Handle")
get_dependency_graph("OrdersDbContext.SaveChangesAsync")
get_dependency_graph("ResilientEventBusWrapper.PublishAsync")
```

**Use when:** Understanding the full call chain before changing a method's behavior.

---

### `get_diagnostics`

Compiler warnings and analyzer errors across the solution or per project.

```
get_diagnostics()
get_diagnostics(project: "ModularTemplate.SampleOrders.Application")
```

**Instead of:** Running `dotnet build` and parsing the output.  
**Use when:** Checking for build issues before starting a feature, or after a refactor.

---

### `get_test_coverage_map`

Heuristic coverage — finds types that have corresponding test classes by naming convention.

```
get_test_coverage_map()
get_test_coverage_map(project: "ModularTemplate.SampleOrders.Application")
```

**How it works:** Looks for `{TypeName}Tests` classes. Reports which handlers, entities, and services have tests and which don't.

**Use when:** Running `/health-check` dimension 4 (Test Coverage), or before a release to find untested handlers.

---

### `detect_antipatterns`

Scans for .NET anti-patterns across the solution.

```
detect_antipatterns()
detect_antipatterns(project: "ModularTemplate.SampleOrders.Application")
```

**Detects in this template context:**
- `async void` methods
- `.Result` / `.Wait()` sync-over-async
- `DateTime.Now` / `DateTime.UtcNow` (should use `TimeProvider`)
- `Guid.NewGuid()` (should use `Guid.CreateVersion7()`)
- Missing `CancellationToken` parameters
- `new HttpClient()` direct construction
- Broad `catch (Exception)` swallowing

**Use when:** Running `/verify`, `/health-check`, or before a PR.

---

### `detect_circular_dependencies`

Finds circular references at project or type level.

```
detect_circular_dependencies()
```

**Critical rule in this template:** Modules must never reference each other's Domain or Application layers. Cross-module communication is integration events only. This tool catches violations immediately.

**Use when:** After adding a new module reference, or as part of architecture review.

---

## Token Cost Reference

| Task | Without MCP | With MCP | Savings |
|------|-------------|----------|---------|
| Find where `ICacheService` is defined | Read 5–10 files (3,000+ tokens) | `find_symbol` (~50 tokens) | ~98% |
| Find all `ICommandHandler` implementations | Grep + read matching files (5,000+ tokens) | `find_implementations` (~150 tokens) | ~97% |
| Understand `Order` entity API | Read `Order.cs` (800+ tokens) | `get_public_api` (~100 tokens) | ~88% |
| Check dependency direction | Parse all `.csproj` files (2,000+ tokens) | `get_project_graph` (~80 tokens) | ~96% |
| Find all dead code | Read every file (50,000+ tokens) | `find_dead_code` (~200 tokens) | ~99% |
| Check for anti-patterns | Read every file manually | `detect_antipatterns` (~150 tokens) | ~99% |

---

## Decision: MCP Tool vs. File Read

Use MCP when you need **targeted information** (a symbol's location, an interface's implementations, a type's API).

Read the file when you need **full context** (understanding the complete logic of a complex method, reading a migration, reviewing a test body).

```
Need to know where Order is defined?          → find_symbol("Order")
Need to read Order's Create method in full?   → Read the file (after find_symbol told you where it is)
Need to know all Order behavioral methods?    → get_public_api("Order")
Need to understand the full Cancel logic?     → Read the file
```

---

## Practical Workflows

### Before Changing an Interface

```
1. get_public_api("IOrderRepository")        — see current contract
2. find_implementations("IOrderRepository")  — find all implementations to update
3. find_references("IOrderRepository")       — find all injection sites
```

### Before Renaming a Type

```
1. find_references("OrderCreatedDomainEvent") — find all usages
2. find_implementations("IIntegrationEventHandler<OrderCreatedIntegrationEvent>") — find all handlers
```

### Before Adding a Pipeline Behavior

```
1. find_implementations("ICommandHandler")   — all handlers affected
2. find_implementations("IQueryHandler")     — all query handlers affected
3. get_project_graph()                       — verify Common.Application is the right layer
```

### Health Check (Dimension 2 — Code Quality)

```
1. detect_antipatterns()                     — anti-patterns at solution level
2. get_diagnostics()                         — compiler warnings
3. find_dead_code()                          — unused symbols
```

### Verifying Module Isolation

```
1. get_project_graph()
2. detect_circular_dependencies()
```

Check that `SampleOrders.*` projects have no references to `SampleSales.*` projects (and vice versa). Cross-module data flows only through integration events.
