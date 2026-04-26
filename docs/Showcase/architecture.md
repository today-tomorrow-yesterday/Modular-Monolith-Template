# .NET 10 Modular Monolith Template — Architecture Reference

> Full architecture grounded in actual code. Intended as the content brief for a website showcasing this template.

## At a Glance

| Category | What ships |
|---|---|
| Architecture | Modular Monolith · DDD · CQRS · Clean Architecture |
| Domain | Result pattern · Domain events · Value objects · Sealed aggregates · Error conventions |
| Persistence | EF Core + Dapper · 5-interceptor pipeline · Soft delete · Audit trail · Column encryption |
| Events | Domain events → Outbox → Integration events → Inbox deduplication · Cache projections |
| Testing | Architecture tests (NetArchTest.Rules) · Domain unit · Application unit · Integration |
| API | Minimal API · URL-segment versioning · Swagger/OpenAPI · Permission-based auth |
| DevOps | Terraform (7 layers, AWS) · GitHub Actions (3 workflows) · OIDC — no static keys |
| Observability | Serilog · Health checks (6 Kubernetes endpoints) · Polly resilience (4-layer pipeline) |
| AI Integration | 27 Claude Code skills · 8 commands · 3 hooks · 15 Roslyn MCP tools |

**Runtime:** .NET 10 · **Language:** C# 14 · **Database:** PostgreSQL (Aurora) · **Cache:** Redis  
**Messaging:** SQS + EventBridge · **Platform:** AWS Fargate

---

## 1. Architecture Foundation

### Modular Monolith

The template implements a modular monolith with Domain-Driven Design: a single deployable unit composed of isolated bounded contexts. Each module is a complete vertical slice — domain through API endpoint — that can be developed, tested, and reasoned about independently.

This is the architectural middle ground that scales teams without scaling operational overhead. Two complete deployment topologies ship together:

| Topology | Host | Use |
|---|---|---|
| Combined monolith | `src/Api/Host/` | Local development, small teams |
| Decomposed services | `src/Api/Host.SampleOrders/`, etc. | Production Fargate, per-module CI/CD |

**The key insight:** the same `AddSampleOrdersModule()` call works in both contexts. Extracting a module to a standalone microservice requires only a new `Program.cs` — which already exists as `Host.SampleOrders`. Zero domain, application, or infrastructure code changes.

### Module Structure

Every bounded context follows an identical five-project structure:

```
{Module}/
├── Domain/                 # Aggregates, value objects, domain events, repository interfaces
├── Application/            # Commands, queries, handlers, FluentValidation validators
├── Infrastructure/         # DbContext, repositories, module DI registration, background jobs
├── Presentation/           # Minimal API endpoints, integration event handlers
└── IntegrationEvents/      # Cross-module event contracts — the ONLY project other modules may reference

test/
├── Domain.Tests/           # Pure entity tests — no mocks, no DI
├── Application.Tests/      # Handler + validator tests (NSubstitute)
└── Integration/            # WebApplicationFactory + Respawn endpoint and event-flow tests
```

### Layer Dependencies

```
Domain
  └── Application            (references Domain only)
       ├── Infrastructure     (references Application + Domain)
       └── Presentation       (references Application + Domain)
            └── API Host       (assembles everything)
```

Architecture tests enforce these rules. Adding a new module brings it under 30+ tests automatically — the `BaseTest` discovery engine uses regex to find any assembly named `Modules.{X}.{Layer}` at runtime. Zero test code changes required.

### Cross-Module Communication

Modules **never** reference each other's Domain or Application layers. All cross-module communication flows through typed integration events defined in the publishing module's `IntegrationEvents/` project:

```csharp
// SampleSales publishes — SampleOrders consumes — neither knows the other's internals
[EventDetailType("mt.sampleSales.productCreated")]
public sealed record ProductCreatedIntegrationEvent(
    Guid Id,
    DateTime OccurredOnUtc,
    Guid ProductId,        // always Guid {EntityName}Id — never "Id" alone
    string Name,
    decimal Price)
    : IntegrationEvent(Id, OccurredOnUtc);
```

For cross-module reads, each module maintains local **cache projections** — read-only copies of another module's data, kept current via integration events, stored in the local database. No cross-module joins. No cross-module availability coupling.

**Why integration events instead of direct service calls:**

| Direct service calls (wrong) | Event-driven bounded contexts (correct) |
|---|---|
| `Orders` calls `IBillingService.CreateInvoice()` directly | `Orders` publishes `OrderPlacedIntegrationEvent` via outbox |
| Both modules share a single `ApplicationDbContext` | Each module owns its own `DbContext` and schema |
| A change to `Billing` breaks `Orders` compilation | Neither module knows the other's internals |
| Can't test `Orders` without standing up `Billing` | Modules can be tested, scaled, or extracted independently |
| Modules can't be split or versioned independently | Teams develop in parallel without merge conflicts |
| No clear ownership — any team edits any module's internals | Publishing module owns its contract; consumers own their handlers |

---

## 2. Domain Layer

### Entity Hierarchy

```
Entity                               src/Common/Domain/Entities/Entity.cs
  └── AuditableEntity                (CreatedByUserId, CreatedAtUtc, ModifiedByUserId, ModifiedAtUtc)
       └── SoftDeletableEntity       (IsDeleted, DeletedAtUtc, DeletedByUserId + virtual Restore())
            └── sealed class {Aggregate} : SoftDeletableEntity, IAggregateRoot
```

`IAggregateRoot` is a pure marker interface. Architecture tests enforce: all implementors are `sealed`, inherit from `Entity`, and child entities expose only `internal` behavioral methods.

Cache projections use a **separate** interface — `ICacheProjection` — which signals the entity does not own its lifecycle:

```csharp
// Aggregate root — owns lifecycle, raises domain events
public sealed class Order : SoftDeletableEntity, IAggregateRoot { ... }

// Cache projection — local read copy, written ONLY via ICacheWriteScope.AllowWrites()
public sealed class ProductCache : ICacheProjection { ... }
```

**Base `Entity`** (`src/Common/Domain/Entities/Entity.cs`):

```csharp
public abstract class Entity
{
    private readonly List<IDomainEvent> _domainEvents = [];

    public Guid Id { get; protected set; } = Guid.CreateVersion7();  // time-ordered, always
    public IReadOnlyCollection<IDomainEvent> DomainEvents => [.. _domainEvents];

    public void ClearDomainEvents() => _domainEvents.Clear();
    protected void Raise(IDomainEvent domainEvent) => _domainEvents.Add(domainEvent);
}
```

All four audit fields on `AuditableEntity` use `internal set` — only `AuditableEntitiesInterceptor` writes them. Domain code cannot set them. The three soft-delete fields on `SoftDeletableEntity` use the same `internal set` pattern.

### Result Pattern

All expected failure paths return `Result` / `Result<T>`. Exceptions are reserved for genuine infrastructure failures.

```csharp
public class Result
{
    public bool IsSuccess { get; }
    public bool IsFailure => !IsSuccess;
    public Error Error { get; }

    public static Result Success() => new(true, Error.None);
    public static Result<TValue> Success<TValue>(TValue value) => new(value, true, Error.None);
    public static Result Failure(Error error) => new(false, error);
    public static Result<TValue> Failure<TValue>(Error error) => new(default, false, error);

    public TResult Match<TResult>(Func<TResult> onSuccess, Func<Error, TResult> onFailure) =>
        IsSuccess ? onSuccess() : onFailure(Error);
}

public class Result<TValue> : Result
{
    [NotNull]
    public TValue Value => IsSuccess ? _value!
        : throw new InvalidOperationException("Cannot access Value on a failed result");

    // Implicit conversion from TValue — returning entity from factory auto-wraps in Success
    public static implicit operator Result<TValue>(TValue? value) =>
        value is not null ? Success(value) : Failure<TValue>(Error.NullValue);

    public TResult Match<TResult>(Func<TValue, TResult> onSuccess, Func<Error, TResult> onFailure) =>
        IsSuccess ? onSuccess(_value!) : onFailure(Error);

    public async Task<TResult> MatchAsync<TResult>(
        Func<TValue, Task<TResult>> onSuccess, Func<Error, Task<TResult>> onFailure) => ...
}
```

**Why Result over exceptions?** Exceptions cost 100–1,000× more than returning a value (stack trace capture). Exception-based control flow is invisible in method signatures — callers discover failure modes at runtime. The mapping table:

| Failure type | Mechanism |
|---|---|
| Domain rule violation | `Result.Failure(Error.Validation(...))` |
| Entity not found (repo) | `throw EntityNotFoundException` → caught by `ExceptionHandlingPipelineBehavior` → `Result.Failure` |
| Validation failure | `ValidationPipelineBehavior` → `Result.Failure(new ValidationError(...))` |
| Infrastructure crash | Exception propagates → pipeline wraps → 500 |

### Error Codes and Conventions

```csharp
public record Error(string Code, string Description, ErrorType Type)
{
    public static Error Validation(string code, string description) => new(code, description, ErrorType.Validation);
    public static Error NotFound(string code, string description) => new(code, description, ErrorType.NotFound);
    public static Error Conflict(string code, string description) => new(code, description, ErrorType.Conflict);
    public static Error Failure(string code, string description) => new(code, description, ErrorType.Failure);
}
```

**Convention: `{Entities}.{ErrorName}` (plural entity prefix):**

```csharp
public static class OrderErrors
{
    // Parameterized errors → static methods (new Error instance each call)
    public static Error NotFound(Guid id) =>
        Error.NotFound("Orders.NotFound", $"The order with ID '{id}' was not found.");

    // Fixed errors → static readonly fields (constructed once)
    public static readonly Error CannotModifyNonPendingOrder =
        Error.Validation("Orders.CannotModifyNonPendingOrder", "Only pending orders can be modified.");

    public static readonly Error AlreadyDeleted =
        Error.Conflict("Orders.AlreadyDeleted", "The order has already been deleted.");
}
```

`ErrorType` maps directly to HTTP status in `ApiResponse.Problem()`: `NotFound` → 404, `Validation` → 400, `Conflict` → 409, `Failure` → 500.

### Static Factory Methods — Private Constructors

Public constructors are banned on aggregate roots. The only valid construction path:

```csharp
public sealed class Customer : SoftDeletableEntity, IAggregateRoot
{
    private Customer() { }   // EF Core only — cannot be called externally

    public CustomerName Name { get; private set; } = default!;
    public Email? Email { get; private set; }

    public static Result<Customer> Create(
        string firstName, string? middleName, string lastName, string? email)
    {
        if (string.IsNullOrWhiteSpace(firstName))
            return Result.Failure<Customer>(CustomerErrors.NameEmpty);

        var customer = new Customer
        {
            Name = CustomerName.Create(firstName, middleName, lastName)
        };
        customer.Raise(new CustomerCreatedDomainEvent());
        return customer;   // implicit operator → Result.Success<Customer>
    }
}
```

Three simultaneous benefits: entities cannot exist in invalid state, domain events are always raised at construction, `private set` properties prevent external mutation of state.

### Domain Events

All domain events are `sealed record` types:

```csharp
// Zero-payload events (handler loads full entity from DB)
public sealed record OrderPlacedDomainEvent() : DomainEvent;
public sealed record CustomerCreatedDomainEvent() : DomainEvent;

// Events with payload (data embedded for handler use)
public sealed record OrderStatusChangedDomainEvent(
    OrderStatus OldStatus, OrderStatus NewStatus) : DomainEvent;
public sealed record OrderLineAddedDomainEvent(Guid LineId) : DomainEvent;
```

`Raise()` is `protected` on `Entity` — only aggregate roots can raise events. Child entities cannot. Events accumulate until `SaveChangesAsync`, where `InsertOutboxMessagesInterceptor` drains them atomically into `messaging.outbox_messages`.

### Value Objects — Two Patterns

**`sealed class` with validation** — for EF Core `OwnsOne` flat column mapping:

```csharp
public sealed class Money : IEquatable<Money>
{
    private Money() { }
    public decimal Amount { get; private set; }
    public string Currency { get; private set; } = "USD";

    public static Result<Money> Create(decimal amount, string currency = "USD")
    {
        if (amount < 0) return Result.Failure<Money>(MoneyErrors.NegativeAmount);
        if (string.IsNullOrWhiteSpace(currency)) return Result.Failure<Money>(MoneyErrors.InvalidCurrency);
        return new Money { Amount = amount, Currency = currency.ToUpperInvariant() };
    }

    internal static Money FromDatabase(decimal amount, string currency) =>
        new() { Amount = amount, Currency = currency };  // bypass validation for reads
}
```

**`sealed record` for structural equality** — no EF mapping, compiler-generated equality:

```csharp
public sealed record CustomerName
{
    private CustomerName() { }
    public string FirstName { get; private init; } = string.Empty;
    public string? MiddleName { get; private init; }
    public string LastName { get; private init; } = string.Empty;
    public string FullName => string.IsNullOrWhiteSpace(MiddleName)
        ? $"{FirstName} {LastName}".Trim()
        : $"{FirstName} {MiddleName} {LastName}".Trim();

    public static CustomerName Create(string firstName, string? middleName, string lastName) =>
        new() { FirstName = firstName, MiddleName = middleName, LastName = lastName };
}
```

### Sealed Classes and Records — Pervasive

| Type | Pattern |
|---|---|
| Aggregate roots | `sealed class {Entity} : SoftDeletableEntity, IAggregateRoot` |
| Child entities | `sealed class {Child} : Entity` |
| Domain events | `sealed record {Name}DomainEvent(...) : DomainEvent` |
| Integration events | `sealed record {Name}IntegrationEvent(...) : IntegrationEvent` |
| Commands / queries | `sealed record {Name}Command(...) : ICommand<Guid>` |
| Command handlers | `internal sealed class {Name}CommandHandler(...)` |
| Endpoints | `internal sealed class {Name}Endpoint : IEndpoint` |
| Pipeline behaviors | `internal sealed class {Name}PipelineBehavior<,>` |
| EF interceptors | `public sealed class {Name}Interceptor : SaveChangesInterceptor` |
| Validators | `internal sealed class {Name}Validator : AbstractValidator<{Command}>` |

Architecture tests (`ConventionTests.cs`) enforce `sealed` on aggregate roots and handlers via `NetArchTest.Rules`.

---

## 3. Application Layer

### Minimal CQRS

Commands and queries are differentiated by marker interfaces. `IBaseCommand` gates the validation pipeline — queries are never validated:

```csharp
public interface IBaseCommand;                                               // validation gate marker
public interface ICommand : IRequest<Result>, IBaseCommand;                 // void command
public interface ICommand<TResponse> : IRequest<Result<TResponse>>, IBaseCommand;

public interface IQuery<TResponse> : IRequest<Result<TResponse>>;           // no IBaseCommand

public interface ICommandHandler<in TCommand, TResponse>
    : IRequestHandler<TCommand, Result<TResponse>>
    where TCommand : ICommand<TResponse>;

// Commands are sealed records — immutable, compiler-generated equality
public sealed record CreateCustomerCommand(
    string FirstName, string? MiddleName, string LastName,
    string? Email, DateOnly? DateOfBirth = null) : ICommand<Guid>;
```

**Handler with C# 12 primary constructor** (no `private readonly` field declarations):

```csharp
internal sealed class CreateCustomerCommandHandler(
    ICustomerRepository customerRepository,
    IUnitOfWork<ISampleOrdersModule> unitOfWork)   // generic TModule prevents wrong DbContext
    : ICommandHandler<CreateCustomerCommand, Guid>
{
    public async Task<Result<Guid>> Handle(CreateCustomerCommand request, CancellationToken ct)
    {
        var result = Customer.Create(request.FirstName, request.MiddleName, request.LastName, request.Email);
        if (result.IsFailure) return Result.Failure<Guid>(result.Error);

        customerRepository.Add(result.Value);
        await unitOfWork.SaveChangesAsync(ct);
        return result.Value.Id;
    }
}
```

### MediatR Pipeline Behaviors

Three behaviors execute outermost-to-innermost for every request:

```
ExceptionHandlingPipelineBehavior   → catches EntityNotFoundException + wraps unexpected exceptions
  RequestLoggingPipelineBehavior    → structured logging + OpenTelemetry activity tags
    ValidationPipelineBehavior      → FluentValidation for IBaseCommand only
      → Handler
```

**ExceptionHandlingPipelineBehavior:**
- `EntityNotFoundException` → uses reflection to call `Result.Failure<T>(error)` with correct generic type
- Handlers **never** null-check after `GetByIdAsync` — the behavior converts the throw to a 404 automatically
- All other exceptions (except `ModularTemplateException` / `OperationCanceledException`) → wrapped → clean 500

**RequestLoggingPipelineBehavior:**
- Parses module name from request namespace (`Modules.SampleOrders.Application.Orders.PlaceOrder` → `SampleOrders`)
- Sets `Activity.Current?.SetTag("request.module", ...)` and `"request.name"` for OTel trace correlation
- `LogInformation` on success · `LogWarning` on failure (with error code and description)

**ValidationPipelineBehavior:**
- Only runs for `IBaseCommand` — queries skipped entirely
- Runs all `IValidator<TRequest>` concurrently via `Task.WhenAll`
- Returns `ValidationError` (subclass of `Error`) bundling all individual failures

### FluentValidation

Auto-discovered via assembly scan — no manual registration per validator:

```csharp
services.AddValidatorsFromAssemblies(moduleAssemblies, includeInternalTypes: true);

internal sealed class PlaceOrderCommandValidator : AbstractValidator<PlaceOrderCommand>
{
    public PlaceOrderCommandValidator()
    {
        RuleFor(x => x.CustomerId).NotEmpty();
        RuleFor(x => x.ProductCacheId).GreaterThan(0);
        RuleFor(x => x.Quantity).GreaterThan(0);
    }
}
```

### Minimal API Endpoints

Three-level hierarchy composes endpoints into versioned route groups:

```csharp
public interface IEndpoint
{
    void MapEndpoint(RouteGroupBuilder group);  // RouteGroupBuilder, NOT IEndpointRouteBuilder
}

internal sealed class PlaceOrderEndpoint : IEndpoint
{
    public void MapEndpoint(RouteGroupBuilder group)
    {
        group.MapPost("/", PlaceOrderAsync)        // relative route — never hardcode /api/v1/...
            .WithName("PlaceOrder")                // REQUIRED — OpenAPI operationId, must be unique
            .WithSummary("Place a new order")
            .MapToApiVersion(new ApiVersion(1, 0)) // REQUIRED — explicit version opt-in
            .Produces<ApiEnvelope<PlaceOrderResponse>>(StatusCodes.Status201Created)
            .ProducesValidationProblem()
            .ProducesProblem(StatusCodes.Status400BadRequest);
    }

    private static async Task<IResult> PlaceOrderAsync(
        PlaceOrderRequest request, ISender sender, CancellationToken ct)
    {
        var command = new PlaceOrderCommand(request.CustomerId, request.ProductCacheId, request.Quantity);
        var result = await sender.Send(command, ct);
        return result.Match(
            id => ApiResponse.Created($"/orders/{id}", new PlaceOrderResponse(id)),
            ApiResponse.Problem);
    }
}
```

**Three `result.Match()` patterns across the API:**

```csharp
result.Match(ApiResponse.Ok, ApiResponse.Problem)                                    // GET query
result.Match(id => ApiResponse.Created($"/path/{id}", new Response(id)), ApiResponse.Problem)  // POST create
result.Match(() => ApiResponse.Success(), ApiResponse.Problem)                       // PUT/DELETE void
```

### Dapper for Complex Reads

EF Core owns all writes and simple reads. Dapper owns CTEs, window functions, aggregations, and cross-schema queries. Each module gets its own `IDbConnectionFactory<TModule>` — scoped to the module's connection pool:

```csharp
var sql =
    $"""
     SELECT
        id          AS {nameof(OutboxMessageResponse.Id)},
        type        AS {nameof(OutboxMessageResponse.Type)},
        content     AS {nameof(OutboxMessageResponse.Content)},
        retry_count AS {nameof(OutboxMessageResponse.RetryCount)}
     FROM messaging.outbox_messages
     WHERE processed_on_utc IS NULL
       AND deleted_at IS NULL          -- CRITICAL: global query filters do NOT apply to Dapper
     ORDER BY occurred_on_utc
     LIMIT {_options.BatchSize}
     FOR UPDATE
     """;
```

`nameof()` in column aliases prevents rename-drift between C# and SQL. **Never use `OwnsOne`/`ToJson` for JSONB columns** — use `VersionedJsonConverter<T>`. **Never use Dapper for writes** — mutations always flow through EF Core to ensure interceptors, domain events, and outbox atomicity.

---

## 4. Infrastructure Layer

### The EF Core Interceptor Pipeline

Five `SaveChangesInterceptor` instances execute in registration order before every `SaveChangesAsync`. This is where all cross-cutting persistence concerns live — domain code never calls these directly:

```
1. CacheWriteGuardInterceptor        blocks ICacheProjection writes outside AllowWrites() scope
2. SoftDeleteInterceptor             converts Deleted state → Modified + stamps IsDeleted, DeletedAtUtc
3. AuditableEntitiesInterceptor      stamps CreatedAt/ModifiedAt/UserId automatically
4. AuditTrailInterceptor             captures field-level changes to audit_logs table
5. InsertOutboxMessagesInterceptor   drains DomainEvents → outbox_messages atomically
```

#### 1. CacheWriteGuardInterceptor

`ICacheProjection` entities can only be written from within an explicit `ICacheWriteScope.AllowWrites()` scope. Uses `AsyncLocal<bool>` — the permission is scoped to the current async call chain, never leaks across concurrent requests:

```csharp
// Integration event handler — only legitimate write path
using var _ = cacheWriteScope.AllowWrites();
await productCacheWriter.UpsertAsync(productCache, cancellationToken);
// Guard resets automatically on using block exit
```

Any save of an `ICacheProjection` entity outside this scope throws `InvalidOperationException` naming the offending entity types. This prevents any code path from accidentally mutating cache tables outside the integration event handler lifecycle.

#### 2. SoftDeleteInterceptor

`context.Remove(entity)` never issues a SQL `DELETE` for `SoftDeletableEntity` instances. The interceptor:
1. Finds all `SoftDeletableEntity` entries in `Deleted` state
2. Converts `EntityState` to `Modified`
3. Sets `IsDeleted = true`, `DeletedAtUtc`, and `DeletedByUserId`

Result: `UPDATE orders SET is_deleted = true, deleted_at_utc = '...'` — the row stays in the database, invisible to all queries via the global `HasQueryFilter(e => !e.IsDeleted)`.

#### 3. AuditableEntitiesInterceptor

- **Added** entities: sets `CreatedAtUtc` and `CreatedByUserId` from `IDateTimeProvider` and `ICurrentUserService`
- **Modified** entities: sets `ModifiedAtUtc` and `ModifiedByUserId`
- Explicitly marks `CreatedAtUtc` and `CreatedByUserId` as `IsModified = false` on updates — no code path can overwrite audit creation fields after initial write

#### 4. AuditTrailInterceptor

The most sophisticated interceptor. Records **field-level changes** for every `IAuditable` entity:

- Captures old and new values for every modified property
- Properties marked `[SensitiveData]` have values **encrypted** before writing to `audit_logs` — auditors see ciphertext, never PII
- Two-phase save for entities with DB-generated PKs: `ConditionalWeakTable<DbContext, List<AuditEntry>>` stashes entries before save, resolves generated PKs after, writes audit rows in a second save
- Tags each `AuditLog` row with `CorrelationId`, `TraceId` (from `Activity.Current`), `UserId`, `UserAgent`

`AuditAction` enum: `Insert`, `Update`, `Delete`, `SoftDelete`, `Restore`, `Unknown`.

#### 5. InsertOutboxMessagesInterceptor

The atomicity guarantee of the outbox pattern. Before each save:
1. Scans all tracked `Entity` instances for non-empty `DomainEvents`
2. Enriches each event's `EntityId` with the entity's `Id`
3. Serializes to `OutboxMessage` records (Newtonsoft JSON)
4. Calls `ClearDomainEvents()` on each entity
5. Adds `OutboxMessage` rows to EF's change tracker

All outbox rows commit in **the same PostgreSQL transaction** as the aggregate changes. If the transaction rolls back, messages never exist. If it commits, messages are guaranteed.

### Soft Delete

```csharp
// EF config — one call handles everything
builder.ConfigureSoftDeleteProperties();

// Equivalent to:
builder.Property(e => e.IsDeleted).HasColumnName("is_deleted");
builder.Property(e => e.DeletedAtUtc).HasColumnName("deleted_at_utc");
builder.Property(e => e.DeletedByUserId).HasColumnName("deleted_by_user_id");
builder.HasQueryFilter(e => !e.IsDeleted);
builder.HasIndex(e => e.IsDeleted).HasDatabaseName($"ix_{tableName}_is_deleted");
```

**Do NOT** add `HasQueryFilter`, `HasIndex`, or column mappings manually — `ConfigureSoftDeleteProperties()` does all five. Manual duplication causes EF model validation errors at startup.

Domain code calls `MarkDeleted()` from the base class — never sets `IsDeleted = true` directly:

```csharp
public Result Delete()
{
    if (IsDeleted) return Result.Failure(OrderErrors.AlreadyDeleted);
    MarkDeleted();   // base class: sets IsDeleted, DeletedAtUtc, DeletedByUserId
    Raise(new OrderDeletedDomainEvent());
    return Result.Success();
}
```

### Column-Level Encryption — `[SensitiveData]`

One attribute. Zero EF config. Full AES-256-GCM encryption.

```csharp
// In Shipment.cs — marking PII shipping address fields
[SensitiveData] public string ShipToName { get; private set; }
[SensitiveData] public string ShipToAddressLine1 { get; private set; }
[SensitiveData] public string ShipToCity { get; private set; }
[SensitiveData] public string ShipToPostalCode { get; private set; }
```

`ModuleDbContext.OnModelCreating` loops all properties and applies converters automatically:

```csharp
// No per-entity configuration needed — adding [SensitiveData] is the complete opt-in
if (property.ClrType == typeof(string))
    property.SetValueConverter(typeof(EncryptionValueConverter));
else
    property.SetValueConverter(
        typeof(JsonEncryptionValueConverter<>).MakeGenericType(property.ClrType));
```

**Stored format:** `{KeyId}:{Base64(Nonce[12] + Ciphertext[N] + Tag[16])}`

The `{KeyId}:` prefix enables key rotation — old ciphertexts carry their version, new keys can be introduced without re-encrypting existing data. AES-GCM authentication tag detects any tampering. Key validation is fail-fast at startup: wrong length, non-Base64, or missing key throws `InvalidOperationException` before the app accepts requests.

**Audit trail encryption:** `AuditTrailInterceptor` also encrypts `[SensitiveData]` property values before writing to `audit_logs`. Auditors see ciphertext, never plaintext.

### JSONB with `VersionedJsonConverter<T>`

JSONB columns use `VersionedJsonConverter<T>` — never `OwnsOne`/`ToJson`. The converter adds schema migration capability:

```csharp
public interface IVersionedDetails
{
    int SchemaVersion { get; }
    [JsonExtensionData]
    Dictionary<string, JsonElement>? ExtensionData { get; set; }
}

public sealed class ProductLineDetails : IVersionedDetails
{
    public int SchemaVersion { get; set; } = 1;
    [JsonExtensionData]
    public Dictionary<string, JsonElement>? ExtensionData { get; set; }
    public string? ProductName { get; set; }
    public string? Sku { get; set; }
}

// EF config
builder.Property(e => e.Details)
    .HasColumnName("details")
    .HasColumnType("jsonb")
    .HasConversion(new VersionedJsonConverter<ProductLineDetails>());
```

When the schema needs to change, `IDetailsUpgrader<T>` implementations migrate the JSONB data forward in memory during deserialization — no migration SQL. `[JsonExtensionData]` captures unknown fields from old schema versions, preventing data loss during forward-compatible reads. The converter uses a custom `DefaultJsonTypeInfoResolver` modifier to support `private set` properties and private constructors on detail classes.

---

## 5. Event-Driven Architecture

### Full Pipeline — Transactional at Every Step

```
Aggregate.Raise(new OrderPlacedDomainEvent())
  ↓
InsertOutboxMessagesInterceptor → messaging.outbox_messages (same transaction)
  ↓
ProcessOutboxJob (Quartz.NET, polling) → FOR UPDATE lock, batch read
  ↓
OrderPlacedDomainEventHandler.Handle() → IEventBus.PublishAsync(OrderPlacedIntegrationEvent)
  ↓
EventBridge → SQS queue (per-module, with DLQ)
  ↓
ProcessSqsJob → reads SQS → messaging.inbox_messages
  ↓
ProcessInboxJob → IdempotentIntegrationEventHandlerBase → integration event handlers
```

### Outbox Pattern — Reliable Publishing

Every module ships with a `ProcessOutboxJob` that extends `ProcessOutboxJobBase<TModule>`. Module-specific class: three lines:

```csharp
internal sealed class ProcessOutboxJob(...) : ProcessOutboxJobBase<ISampleOrdersModule>(...)
{
    protected override string ModuleName => "SampleOrders";
    protected override string Schema => Schemas.Orders;
    protected override Assembly HandlersAssembly => Application.AssemblyReference.Assembly;
}
```

All retry logic, polling, locking, and dead-lettering lives in the base class.

| Behavior | Implementation |
|---|---|
| Retry backoff | 5s → 30s → 2m → 10m → 1h |
| Dead letter | After `MaxRetries` (default 5) — marked processed with error, never retried |
| Concurrency lock | `SELECT ... FOR UPDATE` prevents duplicate processing |
| Single-threaded | `[DisallowConcurrentExecution]` (inherited from base) |
| Circuit breaking | `IFeatureFlagService.IsEnabled(InfrastructureFeatures.Outbox)` — flip to pause without deploy |

### Inbox Pattern — Exactly-Once Delivery

Integration event handlers extend `IdempotentIntegrationEventHandlerBase`. Deduplication key: `(inbox_message_id, handler_class_name)`:

```sql
INSERT INTO messaging.inbox_message_consumers(inbox_message_id, name)
VALUES (@InboxMessageId, @HandlerName)
ON CONFLICT DO NOTHING
```

If `rows_affected == 0` → already processed → return immediately. Single atomic statement, no race condition. Multiple handlers for the same event type each track their own consumed state independently.

### Cross-Module Cache Projections

The pattern for reading another module's data without coupling:

```csharp
// In SampleOrders.Domain — local read copy of SampleSales product data
public sealed class ProductCache : ICacheProjection  // NOT IAggregateRoot
{
    public Guid Id { get; set; }
    public Guid RefProductId { get; set; }   // Ref prefix = cross-module reference FK
    public string Name { get; set; } = string.Empty;
    public decimal Price { get; set; }
    public bool IsActive { get; set; }
    public DateTime LastSyncedAtUtc { get; set; }  // public set — required by interface
}
```

EF config places cache tables in the `cache` schema (not the module's own schema). Unique index on `RefProductId` — one row per source entity.

The write interface lives in **Domain** (not Presentation):

```csharp
public interface IProductCacheWriter  // in SampleOrders.Domain
{
    Task UpsertAsync(ProductCache productCache, CancellationToken ct = default);
}
```

Sync flow: SampleSales publishes `ProductCreatedIntegrationEvent` → SampleOrders Presentation `ProductCreatedIntegrationEventHandler` calls `cacheWriteScope.AllowWrites()` then `productCacheWriter.UpsertAsync(...)` → `CacheWriteGuardInterceptor` permits the write → `ProductCache` row is created/updated.

### Integration Event Naming — Three-Context Naming Rules

| Context | Pattern | Example |
|---|---|---|
| Event property (entity identifier) | `Guid {EntityName}Id` | `Guid ProductId` |
| Cache entity FK | `Guid Ref{EntityName}Id` | `Guid RefProductId` |
| Response DTO FK | `Guid {EntityName}Id` | `Guid ProductId` |

Never use `Ref` prefix in event properties. Never use bare `Id` for entity identifiers in events.

---

## 6. Caching

### `ICacheService` — Redis Abstraction

```csharp
public interface ICacheService
{
    Task<T?> GetAsync<T>(string key, CancellationToken ct = default);
    Task SetAsync<T>(string key, T value, TimeSpan? expiration = null, CancellationToken ct = default);
    Task RemoveAsync(string key, CancellationToken ct = default);
}
```

Backed by Redis via `IDistributedCache`. Zero-allocation serialization via `Utf8JsonWriter` and `ArrayBufferWriter<byte>`. Falls back to in-memory cache if Redis unavailable at startup.

**Key convention:** `{module}:{entity}:{identifier}` defined as static methods in a `{Entity}CacheKeys` class. Cache-aside pattern: `GetAsync` → on miss load from DB → `SetAsync`. Invalidate via `RemoveAsync` in command handlers after `SaveChangesAsync`.

**HybridCache (.NET 10) is deliberately NOT wired** — do not substitute without updating `ICacheService` throughout.

---

## 7. Observability

### Structured Logging (Serilog)

Named property syntax everywhere — string interpolation is never used:

```csharp
// Named properties → queryable in CloudWatch / Datadog / Seq
logger.LogInformation(
    "Processing ProductCreated: ProductId={ProductId}, Name={Name}",
    integrationEvent.ProductId, integrationEvent.Name);

// String interpolation — wrong (allocates even when level disabled, not queryable)
// logger.LogInformation($"Processing ProductCreated: {integrationEvent.ProductId}");
```

**Log level conventions:** `LogInformation` for normal operations, `LogWarning` for recoverable failures and delete/remove events (higher visibility for data-loss signals), `LogError` for infrastructure failures and circuit-breaker events.

**Enrichers:** `FromLogContext` + `WithCorrelationId`. Every log event carries a correlation ID. `AuditContext` captures `CorrelationId` from `IHttpContextAccessor` and `TraceId` from `Activity.Current` — written to every `AuditLog` row.

**PII rules:** `[SensitiveData]` fields are never passed to loggers directly. The audit trail stores ciphertext. Raw JWT claims are never logged.

**`RequestLoggingPipelineBehavior`** wraps every MediatR handler and sets OTel activity tags:

```csharp
Activity.Current?.SetTag("request.module", moduleName);
Activity.Current?.SetTag("request.name", requestName);
```

*Note: The template uses `System.Diagnostics.Activity` (W3C-compatible tracing primitive) but does not include OpenTelemetry SDK exporters. OTel exporters are left for teams to add based on their observability stack.*

### Health Checks

Seven distinct check types, six Kubernetes-ready endpoints:

| Endpoint | Kubernetes probe | What it checks |
|---|---|---|
| `/health` | General monitoring | All checks |
| `/health/live` | Liveness | Always 200 (no checks run) |
| `/health/ready` | Readiness | Database + Redis only |
| `/health/startup` | Startup | Database only |
| `/health/messaging` | Messaging | Outbox lag + inbox lag + SQS queue depth |
| `/health/modules` | Per-module | Database-level health per schema |

`OutboxLagHealthCheck` and `InboxLagHealthCheck` track message count and age thresholds — a growing backlog surfaces as `Degraded` before becoming `Unhealthy`. All health endpoints are `.AllowAnonymous()`.

### Resilience (Polly v8)

`ResilientEventBusWrapper` decorates `IEventBus` in production with a four-layer Polly pipeline:

```
Total timeout (30s default)      — hard outer limit for the full publish operation
  Retry (3 attempts, exp + jitter) — recovers from transient failures
    Circuit breaker (20% / 10s / 30s break) — prevents cascade failures
      Per-attempt timeout (10s)   — prevents one attempt from consuming the total
```

All thresholds from `IOptions<ResilienceOptions>`. Startup validation enforces `AttemptTimeoutSeconds < TotalTimeoutSeconds`. All events logged at appropriate levels: retries at `Warning`, circuit open at `Error`, circuit close at `Information`.

---

## 8. Authentication and Authorization

### JWT Bearer — Provider-Agnostic

Supports Azure AD (via `TenantId`), Auth0, Okta, or any OIDC provider:

```json
{
  "Authentication": {
    "TenantId": "...",        // Azure AD: auto-derives authority
    "Audience": "api://...",
    "RequireHttpsMetadata": true,
    "ValidateIssuer": true
  }
}
```

### Permission-Based Authorization — Dynamic Policies

Four interlocking components — no pre-registration needed for new permissions:

1. **`PermissionAuthorizationPolicyProvider`** — any string becomes a policy on demand. `.RequireAuthorization("Orders.Read")` just works.
2. **`CustomClaimsTransformation`** — runs on every authenticated request, calls `IPermissionService.GetUserPermissionsAsync(userId)`, injects `Permission` claims.
3. **`PermissionAuthorizationHandler`** — checks `context.User.GetPermissions()` against required permission.
4. **`DefaultPermissionService`** — ships as a stub returning empty permissions. Registered via `TryAddScoped` — replace by registering your own `IPermissionService`.

---

## 9. Testing Architecture

### Architecture Tests — The Hidden Gem Most Codebases Don't Have

A solution-level `ArchitectureTests` project (`test/ArchitectureTests/`) using `NetArchTest.Rules v1.3.2` enforces the full layer dependency graph, module isolation rules, and naming conventions automatically.

**Auto-discovery engine** (`BaseTest.cs`): regex-based assembly discovery at test runtime. Pattern: `Modules.{X}.{Layer}`. Add a new module — all 30+ tests apply instantly. Zero test code changes.

**Layer dependency rules enforced for every auto-discovered module:**

```
AllModuleDomains_ShouldNotDependOn_Application
AllModuleDomains_ShouldNotDependOn_Infrastructure
AllModuleDomains_ShouldNotDependOn_Presentation
AllModuleDomains_ShouldNotDependOn_OtherModules
AllModuleApplications_ShouldNotDependOn_Infrastructure
AllModuleApplications_ShouldNotDependOn_OtherModules
AllModuleInfrastructures_ShouldNotDependOn_OtherModules  (except IntegrationEvents — allowed)
AllModulePresentations_ShouldNotDependOn_Infrastructure
AllModulePresentations_ShouldNotDependOn_OtherModules   (except IntegrationEvents — allowed)
```

**Convention rules** (`ConventionTests.cs`) — 10 specific rules via reflection:

| Rule | What it catches |
|---|---|
| `IntegrationEvents_MustBeRecords` | Integration event `class` types (must be `record`) |
| `Handlers_MustBeSealed` | Handler types without `sealed` |
| `Handlers_MustNotBePublic` | Handler types with `public` visibility (must be `internal`) |
| `AggregateRoots_MustBeSealed` | Aggregates without `sealed` |
| `AggregateRoots_MustInheritFrom_EntityBaseClass` | `IAggregateRoot` without `Entity` base |
| `NonAggregateEntities_ShouldOnlyHaveInternalMethods` | Child entities with public behavioral methods |
| `Domain_ShouldNotDependOn_InfrastructureConcerns` | Domain referencing EF Core, Dapper, Redis, Quartz |
| `Infrastructure_ShouldNotDefine_CommandsOrQueries` | Infrastructure types implementing `IBaseCommand` |
| `EndpointClasses_MustImplement_IEndpoint` | Classes named `*Endpoint` without `IEndpoint` |
| `RepositoryImplementations_MustBeIn_Infrastructure` | Repository implementations outside Infrastructure |

**Completeness check:** `AllModules_ShouldHaveAllFourLayers` — every discovered module must have Domain, Application, Infrastructure, and Presentation assemblies.

### Domain Unit Tests — Pure, No Mocks

```csharp
[Fact]
public void Place_WithValidCustomer_RaisesOrderPlacedDomainEvent()
{
    var result = Order.Place(ValidCustomerId);

    Assert.True(result.IsSuccess);
    Assert.Contains(result.Value.DomainEvents, e => e is OrderPlacedDomainEvent);
}

[Fact]
public void Cancel_AfterDelivery_ReturnsFailure_NoEventsRaised()
{
    var order = CreateDeliveredOrder();
    order.ClearDomainEvents();   // isolate — only care about events from Cancel()

    var result = order.Cancel();

    Assert.True(result.IsFailure);
    Assert.Equal(OrderErrors.CannotCancelDeliveredOrder, result.Error);
    Assert.Empty(order.DomainEvents);
}
```

### Application Unit Tests — NSubstitute + DidNotReceive()

```csharp
private readonly ICustomerRepository _repository = Substitute.For<ICustomerRepository>();
private readonly IUnitOfWork<ISampleOrdersModule> _unitOfWork = Substitute.For<IUnitOfWork<ISampleOrdersModule>>();
private readonly CreateCustomerCommandHandler _sut;

public CreateCustomerCommandHandlerTests() =>
    _sut = new CreateCustomerCommandHandler(_repository, _unitOfWork);

[Fact]
public async Task Handle_WithValidCommand_AddsAndSaves()
{
    var result = await _sut.Handle(new CreateCustomerCommand("John", null, "Doe", null), default);

    Assert.True(result.IsSuccess);
    _repository.Received(1).Add(Arg.Is<Customer>(c => c.Name.FirstName == "John"));
    await _unitOfWork.Received(1).SaveChangesAsync(Arg.Any<CancellationToken>());
}

[Fact]
public async Task Handle_WithEmptyFirstName_DoesNotAddOrSave()
{
    var result = await _sut.Handle(new CreateCustomerCommand("", null, "Doe", null), default);

    Assert.True(result.IsFailure);
    _repository.DidNotReceive().Add(Arg.Any<Customer>());   // side effects verified
    await _unitOfWork.DidNotReceive().SaveChangesAsync(Arg.Any<CancellationToken>());
}
```

`DidNotReceive()` is a first-class test concern — every failure-path test explicitly proves no side effects occurred.

### Integration Tests — WebApplicationFactory + Respawn

`IntegrationTestFixture<TEntryPoint>` boots the real `Program.cs`:
- Forces `Development` environment → EF Core migrations run at startup
- Sets deterministic test `ENCRYPTION_KEY` → encrypted columns work without Secrets Manager
- Replaces `IEventBus` with `SpyEventBus` or `InMemoryEventBus` for event assertions
- Respawn wipes entire test database before each test (with targeted cleanup for shared reference data fixtures)

**Two collection patterns:**

| Collection | Isolation | Cleanup |
|---|---|---|
| Endpoint tests | Shared fixture (reference data survives) | Targeted DELETE by ID in `DisposeAsync` |
| Event-producer tests | Full `ResetDatabaseAsync()` before each test | Full Respawn reset |

**`SpyEventBus`** — hand-rolled test double:

```csharp
public sealed class SpyEventBus : IEventBus
{
    public T GetSingle<T>() where T : IIntegrationEvent => (T)_events.Single(e => e is T);
    public bool HasEvent<T>() where T : IIntegrationEvent => _events.Any(e => e is T);
    public void Clear() => _events.Clear();  // mid-test spy reset between create and update phases
}
```

**`FlushOutboxAsync()`:** triggers the Quartz `ProcessOutboxJob` by key, then polls `messaging.outbox_messages WHERE processed_on_utc IS NULL` with 100ms intervals up to 5 seconds.

**FluentValidation tests:**

```csharp
var result = _sut.TestValidate(command);
result.ShouldHaveValidationErrorFor(x => x.FirstName).WithErrorMessage("First name is required.");
result.ShouldNotHaveAnyValidationErrors();  // full happy-path assertion
```

---

## 10. DevOps and Infrastructure

### Terraform — 7 Sequential Deployment Layers

Each layer has independent remote state (S3 + DynamoDB):

| Layer | Path | What it provisions |
|---|---|---|
| core-shared | `terraform/core-shared/` | Route53, ACM wildcard cert, GitHub OIDC provider, IAM deploy role |
| core-network | `terraform/core-network/` | VPC, subnets, Internet Gateway, NAT gateways, route tables |
| core | `terraform/core/` | ECS Fargate cluster, ECR repositories (keep last 20), CloudWatch |
| core-database | `terraform/core-database/` | Aurora PostgreSQL, managed master password (Secrets Manager), autoscaling |
| core-migration | `terraform/core-migration/` | `null_resource` running `dotnet ef database update` via `local-exec`, keyed on migration file SHA |
| sample-orders | `terraform/sample-orders/` | ALB, ECS Fargate service, Route53 record, SQS + DLQ, EventBridge rule |
| sample-sales | `terraform/sample-sales/` | Same structure as sample-orders |

**Platform:** entirely AWS — Fargate, Aurora PostgreSQL, SQS, EventBridge, ECR, Secrets Manager, Route53, ACM.

**No static AWS credentials** — GitHub Actions OIDC (`id-token: write`) throughout. Per-service IAM roles scoped to minimum required permissions.

**Reusable Terraform modules** (`terraform/terraform-modules/`):
- `domain-module` — ALB, ECS Fargate service, health check at `/health`, Route53 A record, IAM task/execution roles
- `worker-module` — ECS Fargate service without ALB (background worker, no inbound ports)
- `event-integration` — SQS queue + DLQ, EventBridge rule, SQS policy

### GitHub Actions — 3 Workflows

| Workflow | Trigger | What it does |
|---|---|---|
| `build.yml` | `workflow_dispatch` | Build → unit tests → coverage delta PR comment → Docker image → ECR push |
| `deploy.yml` | `workflow_dispatch` | Full infra: 7 Terraform layers in sequence → EF migrations → module deploys |
| `deploy-module.yml` | Auto on `workflow_run` | Fast per-module ECS task update — no Terraform re-run |

Coverage job: `ReportGenerator` produces HTML + Markdown + badge, posts delta summary as sticky PR comment, archives HTML artifact 90 days.

**EF migrations in CI:** `ENCRYPTION_KEY` from secrets is required — `[SensitiveData]` value converters prevent EF from building the model without it.

### Dual-Topology Design

The template ships two complete deployment configurations simultaneously:

**Combined monolith** (`src/Api/Host`): All modules in one process. One ECS task. Swagger UI with module dropdown. `AddCommonApplication` takes all three module assemblies.

**Decomposed services** (`src/Api/Host.SampleOrders`, etc.): Each module as its own Fargate service with its own Dockerfile, ECR repository, ALB, and Route53 FQDN. `AddCommonApplication` takes only the one module's assembly.

The same `AddSampleOrdersModule()` call works in both contexts. Extracting a module to standalone: only the host `Program.cs` changes. Zero domain, application, or infrastructure code changes needed.

---

## 11. API Surface

### OpenAPI / Swagger

Swashbuckle v10.1.0 with three configuration modes:
- **Combined host:** one SwaggerDoc per module, dropdown switcher (`sampleorders` / `samplesales` / `sampleshipments`)
- **Per-module host:** single SwaggerDoc for that module
- **Simple fallback:** for hosts without module endpoints at startup

`CustomOperationIds` uses `.WithName("UniqueOperationId")` from each endpoint — without this, shared method names produce duplicate `operationId`s that break generated API clients (NSwag, Kiota, OpenAPI Generator).

Two custom `IOperationFilter` implementations: `RequestBodyExampleOperationFilter` and `SeedParameterExampleFilter` inject example bodies into Swagger UI.

### API Versioning

`Asp.Versioning.Http` v8.1.1, URL segment strategy:

```
GET /api/v1/orders/{orderId}
GET /api/v2/catalogs              ← V2 endpoint with feature flag gate
```

V2 endpoints gated behind feature flags:

```csharp
.MapToApiVersion(new ApiVersion(2, 0))
.RequireFeature(SampleSalesFeatures.CatalogV2Pagination);
```

`ReportApiVersions = true` adds `api-supported-versions` response header. Default version: 1.0.

---

## 12. Sample Modules

Two fully-wired sample modules demonstrate every pattern end-to-end.

### SampleOrders (schema: `orders`)

**Domain:** `Order` (aggregate — status machine, soft delete, line items with JSONB details), `Customer` (aggregate — name value object, email value object, contacts), `ProductCache` (cross-module cache projection)

**Commands:** `PlaceOrder`, `CreateCustomer`, `UpdateOrderStatus`, `AddOrderLine`, `DeleteOrder`

**Queries:** `GetOrderById`, `GetAllOrders`

**Publishes:** `OrderPlacedIntegrationEvent` → consumed by SampleSales

**Consumes:** `ProductCreatedIntegrationEvent` from SampleSales → populates `ProductCache`

### SampleSales (schema: `sample`)

**Domain:** `Product` (aggregate), `Catalog` (aggregate — many-to-many product membership), `OrderCache` (cross-module cache projection)

**Commands:** `CreateProduct`, `CreateCatalog`, `AddProductToCatalog`

**Queries:** `GetAllCatalogs` (v1 + v2 with pagination)

**Publishes:** `ProductCreatedIntegrationEvent` → consumed by SampleOrders

**Consumes:** `OrderPlacedIntegrationEvent` from SampleOrders → populates `OrderCache`

---

## 13. What You Get Out of the Box

| Feature | Status |
|---|---|
| Modular monolith + DDD structure | ✅ Complete |
| Result pattern (`Result<T>`, `Error`, `ValidationError`) | ✅ Complete |
| Minimal CQRS (MediatR v12 — locked, no commercial upgrade) | ✅ Complete |
| 3-behavior MediatR pipeline | ✅ Complete |
| Global exception handler (Problem Details RFC 9457) | ✅ Complete |
| Minimal API endpoints + URL-segment versioning | ✅ Complete |
| FluentValidation (auto-scan, pipeline-integrated) | ✅ Complete |
| EF Core + Dapper hybrid data access | ✅ Complete |
| 5-interceptor pipeline | ✅ Complete |
| Soft delete (interceptor + global query filter) | ✅ Complete |
| Audit trail (field-level change log) | ✅ Complete |
| Column-level encryption — AES-256-GCM (`[SensitiveData]`) | ✅ Complete |
| Cache write guard (`ICacheWriteScope`, `AsyncLocal<bool>`) | ✅ Complete |
| JSONB with schema versioning (`VersionedJsonConverter<T>`) | ✅ Complete |
| Outbox pattern — Quartz.NET, exponential backoff, dead letter | ✅ Complete |
| Inbox pattern — exactly-once via `ON CONFLICT DO NOTHING` | ✅ Complete |
| Cross-module cache projections (`ICacheProjection`) | ✅ Complete |
| Application-level caching (`ICacheService`, Redis) | ✅ Complete |
| Structured logging — Serilog, named properties, correlation ID | ✅ Complete |
| Health checks — 7 types, 6 Kubernetes-ready endpoints | ✅ Complete |
| Polly resilience — 4-layer pipeline on `IEventBus` | ✅ Complete |
| JWT Bearer + dynamic permission-based authorization | ✅ Complete |
| OpenAPI / Swagger — per-module docs, module dropdown | ✅ Complete |
| Architecture tests — auto-discovery, 30+ rules, zero maintenance | ✅ Complete |
| Domain unit tests — pure entity tests, no mocks | ✅ Complete |
| Application unit tests — NSubstitute, `DidNotReceive()` | ✅ Complete |
| Integration tests — WebApplicationFactory + Respawn + SpyEventBus | ✅ Complete |
| Terraform — 7 layers, AWS Fargate + Aurora + SQS + EventBridge | ✅ Complete |
| GitHub Actions — 3 workflows, OIDC, coverage delta PR comment | ✅ Complete |
| Dual-topology deployment (monolith ↔ decomposed services) | ✅ Complete |
| 27 Claude Code skills | ✅ Complete |
| 8 Claude Code commands | ✅ Complete |
| 3 Claude Code hooks (2 automatic, 1 git pre-commit) | ✅ Complete |
| 15 Roslyn MCP tools (30–150 tokens vs 500–2,000+ for file reads) | ✅ Complete |
| OpenTelemetry exporters | ⬜ Left for team |
| `DefaultPermissionService` implementation | ⬜ Replace with real identity store |
| AWS resource ARNs / connection strings in tfvars | ⬜ Fill `REPLACE_WITH_*` placeholders |

---

## 14. Claude Code AI Integration

The template ships with an AI context layer built into the project structure. Every Claude Code session reads this context automatically — developers get senior-level architectural guidance from session one.

### CLAUDE.md — The Architectural Contract

`CLAUDE.md` at the repo root encodes every architectural decision as machine-readable rules. Claude loads it at session start and applies the constraints to everything it generates — without being asked:

- Seven specific GUID and identifier naming rules (when `{EntityName}Id` vs `Ref{EntityName}Id` vs bare `Id`)
- Entity base class selection decision table (aggregate root vs cache projection vs child entity)
- Every endpoint requirement (RouteGroupBuilder, relative routes, `.WithName()`, `.MapToApiVersion()`)
- EF Core rules (when `VersionedJsonConverter<T>` vs `OwnsOne`, when NOT to call `.Ignore(DomainEvents)`)
- Error code conventions (`{Entities}.{ErrorName}`, static readonly vs static method)
- MediatR package lock (v12 only — v13+ is commercial)
- 35-row skills reference table mapping every task to the right skill
- 15 Roslyn MCP tool descriptions with token cost guidance

### 27 Skills — Architecture Encoded as Context

Each skill is a structured markdown file in `.claude/skills/` that Claude loads before performing a specific task. Skills encode not just patterns but the reasoning behind them — so Claude applies rules correctly in novel situations, not just copies surface forms.

**Domain skills:** `domain-modeling` · `error-handling` · `soft-delete` · `integration-event` · `cross-module-cache`

**Application skills:** `endpoint` · `caching` · `dapper-queries` · `migration-workflow` · `outbox-inbox`

**Infrastructure skills:** `ef-core-patterns` · `cross-module-cache` (infrastructure side)

**Cross-cutting skills:** `modern-csharp` · `resilience` · `authentication` · `httpclient-factory` · `logging-observability`

**Workflow skills:** `verification` · `code-review-checklist` · `security-scan` · `health-check` · `session-management` · `autonomous-loops` · `conventions` · `module-architecture` · `new-module`

### 8 Commands — Workflows in One Word

| Command | What it does |
|---|---|
| `/new-module Billing` | Scaffolds complete bounded context — 9 projects, ~60 files, DI wiring, host registration |
| `/verify` | Build → tests → convention scan (Guid.NewGuid, braceless if, missing .WithName) → dead code |
| `/migration AddBillingTable` | Add → review generated SQL → confirm → apply. Nothing runs unreviewed. |
| `/health-check` | 8-dimension graded report card using Roslyn MCP tools. GPA + prioritized roadmap. |
| `/security-scan` | 6-layer audit: packages, secrets, OWASP, auth config, CORS, sensitive data. |
| `/build-fix` | Bounded loop (max 5 iterations) with progress-or-exit and regression detection. |
| `/session-start` | Reads handoff + memory + git state. 3-line current-state summary. |
| `/wrap-up` | Writes `.claude/handoff.md` for next session. Completed/pending/learned/branch/build-status. |

### 3 Hooks — Enforcement Without Discipline

**`post-edit-format.sh`** (Claude Code PostToolUse — automatic):
Runs `dotnet format --include <file> --no-restore` after every `.cs` file Claude writes. Finds the nearest `.csproj` or `.sln` by walking up the directory tree. Every file Claude writes is formatted to project standards — no manual format step.

**`pre-bash-guard.sh`** (Claude Code PreToolUse — automatic):
Blocks before destructive shell commands execute: `git push --force`, `git reset --hard`, `git checkout --`, `git clean -f`, `rm -rf` outside of safe paths. Claude gets an error and must get explicit user confirmation. Hard safety layer for autonomous sessions.

**`pre-commit-antipattern.sh`** (Git pre-commit — install once per working copy):
Blocks `git commit` for any developer on five anti-patterns in staged `.cs` diffs:

| Pattern | Error message |
|---|---|
| `DateTime.Now` / `DateTime.UtcNow` | "inject TimeProvider instead" |
| `new HttpClient()` | "register via IHttpClientFactory" |
| `async void` | "use async Task (exceptions are swallowed)" |
| `.Result` / `.Wait()` / `.GetResult()` | "await instead (sync-over-async deadlocks)" |
| `Guid.NewGuid()` | "use Guid.CreateVersion7() (time-ordered, better DB perf)" |

Checks only added lines (`+` in diff) — never flags existing code. Install: `cp .claude/hooks/pre-commit-antipattern.sh .git/hooks/pre-commit && chmod +x .git/hooks/pre-commit`.

### 15 Roslyn MCP Tools — Semantic Navigation at 10× Less Cost

The Roslyn Navigator MCP server connects Claude Code to the .NET compiler's semantic model. Install once: `dotnet tool install -g CWM.RoslynNavigator`. The `.mcp.json` at the repo root registers it for every developer.

| Question | File reads | Roslyn MCP |
|---|---|---|
| What implements `ICommandHandler`? | Open every handler file — 500–2,000 tokens each | `find_implementations` — 30–80 tokens |
| Who calls `Order.Create()`? | Grep + open matching files — 1,000+ tokens | `find_callers` — 30–100 tokens |
| Any `Guid.NewGuid()` in the solution? | Regex grep — misses generated code, hits comments | `detect_antipatterns` — semantic, 60 tokens |
| Cross-module boundary violations? | Manually inspect project references | `detect_circular_dependencies` — 150 tokens |
| What's `Order`'s inheritance chain? | Read entity file + base class files | `get_type_hierarchy` — 40 tokens |
| Which handlers have no test coverage? | Compare test file names manually | `get_test_coverage_map` — 50 tokens |

---

## 15. Knowledge Base — Architectural Decision Records

Five knowledge documents in `.claude/knowledge/` that Claude loads when the topic is relevant:

**`adr-result-over-exceptions.md`** — ADR-001. Why `Result<T>` over exceptions for domain control flow. Exception cost analysis (100–1,000× overhead). The two failure categories. Error→HTTP status mapping table. The `EntityNotFoundException` pipeline contract.

**`adr-ef-core-with-dapper.md`** — ADR-002. EF Core for writes + simple reads; Dapper for complex reads. 8-scenario decision table. All 9 EF Core conventions. The soft-delete Dapper gotcha. How `IDbConnectionFactory<TModule>` shares the connection pool.

**`common-antipatterns.md`** — 15 anti-patterns with before/after code examples and specific failure consequences. The 5 that the pre-commit hook blocks mechanically, plus 10 more (catching `System.Exception` broadly, service locator, scoped services in singletons, missing `CancellationToken`, missing `.Include()` for navigation properties, etc.).

**`package-recommendations.md`** — Approved packages with rationale and "when NOT to use." MediatR v12 lock. Why `HybridCache` is not wired. Why Testcontainers is not used. Packages explicitly excluded (MassTransit, Wolverine, AutoMapper) with reasons.

**`roslyn-navigator.md`** — Full reference for all 15 MCP tools with this-codebase-specific examples, token cost comparison table, practical workflow recipes, and known false-positive patterns for `find_dead_code` in this codebase.
