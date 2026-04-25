---
name: dapper-queries
description: Use when writing complex read-side queries that need raw SQL - covers IDbConnectionFactory injection, QueryAsync patterns, column aliasing, and when to choose Dapper over EF Core
---

# Dapper Queries

## Concept

Use Dapper for read-side projections where EF Core becomes verbose or slow: complex joins across multiple tables, aggregations, reporting queries, or cases where you need explicit SQL control for performance. **Never use Dapper for writes** — mutations always go through EF Core repositories and the unit of work to ensure domain events, change tracking, and outbox message insertion stay in the same transaction.

Dapper runs over the same Postgres connection as EF Core via `IDbConnectionFactory<I{Module}Module>`. The factory returns an open `DbConnection` — use it with `QueryAsync<T>` and clean up with `await using`. Column aliases in SQL must match C# property names exactly (or use a strongly typed record with matching property names).

## Sample Module Reference

> The outbox/inbox background jobs in Common.Infrastructure are the canonical Dapper examples in this template. They show the connection factory pattern, SQL formatting, and result record type conventions.

| Pattern | File |
|---------|------|
| `IDbConnectionFactory<TModule>` interface | `src/Common/Application/Persistence/IDbConnectionFactoryOfTModule.cs` |
| `DbConnectionFactory<TModule>` implementation | `src/Common/Infrastructure/Persistence/DbConnectionFactory.cs` |
| QueryAsync with column aliases | `src/Common/Infrastructure/Outbox/Job/ProcessOutboxJobBase.cs` |
| ExecuteAsync (write via Dapper — idempotency only) | `src/Common/Infrastructure/Outbox/Handler/IdempotentDomainEventHandlerBase.cs` |
| Module DI registration | `src/Modules/SampleOrders/Infrastructure/SampleOrdersModule.cs` (see `AddModuleDataSource`) |

---

## When to Use Dapper vs EF Core

| Use Case | Use |
|----------|-----|
| Aggregate load (with children, navigation props) | EF Core + Repository |
| Simple filter + project to response DTO | EF Core query handler |
| Multi-table join with aggregation | **Dapper** |
| Reporting / analytics query | **Dapper** |
| Writes (insert, update, delete) | EF Core only — never Dapper |
| Idempotency checks (outbox/inbox infra) | Dapper (already handled by base classes) |

---

## Templates

### 1. Inject the Connection Factory

```csharp
internal sealed class Get{Entity}ReportQueryHandler(
    IDbConnectionFactory<I{Module}Module> dbConnectionFactory)
    : IQueryHandler<Get{Entity}ReportQuery, IReadOnlyCollection<{Entity}ReportItem>>
{
    public async Task<Result<IReadOnlyCollection<{Entity}ReportItem>>> Handle(
        Get{Entity}ReportQuery query,
        CancellationToken cancellationToken)
    {
        await using var connection = await dbConnectionFactory.OpenConnectionAsync();

        // ... query below
    }
}
```

---

### 2. QueryAsync — Single Result Set

```csharp
const string sql = $"""
    SELECT
        e.id               AS {nameof({Entity}ReportItem.Id)},
        e.name             AS {nameof({Entity}ReportItem.Name)},
        e.created_at_utc   AS {nameof({Entity}ReportItem.CreatedAtUtc)},
        c.field1           AS {nameof({Entity}ReportItem.CacheField)}
    FROM {schema}.{entities} e
    LEFT JOIN cache.{cache_table} c ON c.ref_{entity}_id = e.id
    WHERE e.is_deleted = false
      AND e.status = @Status
    ORDER BY e.created_at_utc DESC
    LIMIT @PageSize OFFSET @Offset
    """;

var results = await connection.QueryAsync<{Entity}ReportItem>(
    sql,
    new
    {
        Status = query.Status.ToString(),
        PageSize = query.PageSize,
        Offset = (query.Page - 1) * query.PageSize
    });

return results.ToList().AsReadOnly();
```

---

### 3. Response Record Type

```csharp
// In the same file as the query/handler, or in the Application/{Feature} folder
internal sealed record {Entity}ReportItem(
    Guid Id,
    string Name,
    DateTime CreatedAtUtc,
    string? CacheField);
```

**Rules for result records:**
- Property names must match SQL column aliases exactly (case-insensitive in Dapper, but keep consistent)
- Use `nameof()` in SQL aliases to bind the two together and prevent name-drift
- Mark as `internal` — these are projection types, not public API contracts

---

### 4. QueryAsync — Multiple Columns with Parameters

```csharp
var sql = $"""
    SELECT
        id     AS {nameof(SummaryItem.Id)},
        total  AS {nameof(SummaryItem.Total)},
        count  AS {nameof(SummaryItem.Count)}
    FROM {schema}.{entities}
    WHERE created_at_utc >= @From
      AND created_at_utc < @To
    """;

var items = await connection.QueryAsync<SummaryItem>(
    sql,
    new { From = query.From, To = query.To });
```

---

### 5. Transactions (When Needed)

```csharp
await using var connection = await dbConnectionFactory.OpenConnectionAsync();
await using var transaction = await connection.BeginTransactionAsync(cancellationToken);

try
{
    var results = await connection.QueryAsync<T>(sql, parameters, transaction: transaction);
    // ... additional queries

    await transaction.CommitAsync(cancellationToken);
    return results.ToList().AsReadOnly();
}
catch
{
    await transaction.RollbackAsync(cancellationToken);
    throw;
}
```

---

## Key Rules

- **`await using`** on both `connection` and `transaction` — `DbConnection` implements `IAsyncDisposable`
- **`nameof()` in SQL aliases** — prevents rename-drift between C# and SQL
- **Parameters via anonymous object** — never string interpolation in SQL (SQL injection risk)
- **`OpenConnectionAsync()`** returns an already-open connection — do NOT call `.Open()` again
- **Read only** — Dapper queries in application handlers are always reads. The outbox/inbox infrastructure uses `ExecuteAsync` internally, but that's isolated to base class infrastructure, not handler code
- **Same database** — Dapper uses the same Postgres database as EF Core for the module; `IDbConnectionFactory<I{Module}Module>` is keyed to the module's connection string

---

## Registration (Already Done)

`IDbConnectionFactory<I{Module}Module>` is registered automatically by `AddModuleDataSource<I{Module}Module>(connectionString)` in your module's `AddPersistence()` method. No additional registration needed to inject it into a query handler.

---

## Checklist

- [ ] `IDbConnectionFactory<I{Module}Module>` injected (not raw `IDbConnection` or `NpgsqlConnection`)
- [ ] `await using var connection = await dbConnectionFactory.OpenConnectionAsync()`
- [ ] SQL column aliases use `nameof()` to match C# record property names
- [ ] Parameters via anonymous object — no string interpolation in SQL
- [ ] Result record is `internal sealed record`
- [ ] No Dapper for writes — mutations use EF Core repositories only
- [ ] `await using` on connection and transaction (not just `using`)
