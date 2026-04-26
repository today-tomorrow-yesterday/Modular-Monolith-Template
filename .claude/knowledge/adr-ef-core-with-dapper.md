# ADR-002: EF Core for Writes, Dapper for Complex Reads

## Status
Accepted

## Context

.NET data access options evaluated:

| Option | Strengths | Weaknesses |
|--------|-----------|------------|
| EF Core only | Migrations, change tracking, LINQ, relationships | LINQ translation limits for complex queries |
| Dapper only | Full SQL control, maximum performance | No migrations, no change tracking, more boilerplate |
| EF Core + Dapper | Best of both | Two mental models, two connection strategies |
| Raw ADO.NET | Maximum control | Extremely verbose, error-prone |

## Decision

**EF Core for all writes and simple reads. Dapper for complex read queries.**

The boundary:
- **EF Core:** Creating, updating, and deleting entities. Loading aggregates with navigation properties. Simple queries with LINQ.
- **Dapper:** Reporting queries with CTEs, window functions, cross-module joins, or aggregations that LINQ cannot translate cleanly.

### EF Core — All Writes

```csharp
internal sealed class CreateOrderCommandHandler(
    IOrderRepository orderRepository,
    IUnitOfWork unitOfWork) : ICommandHandler<CreateOrderCommand, Guid>
{
    public async Task<Result<Guid>> Handle(CreateOrderCommand command, CancellationToken ct)
    {
        var result = Order.Create(command.CustomerId, command.Description);
        if (result.IsFailure)
        {
            return Result.Failure<Guid>(result.Error);
        }

        orderRepository.Add(result.Value);
        await unitOfWork.SaveChangesAsync(ct);
        return result.Value.Id;
    }
}
```

### EF Core — Simple Reads (Project to DTOs)

```csharp
public async Task<OrderResponse?> GetByIdAsync(Guid id, CancellationToken ct = default)
{
    return await _context.Orders
        .AsNoTracking()
        .Where(o => o.Id == id)
        .Select(o => new OrderResponse(o.Id, o.Description, o.Status.ToString(), o.CreatedAt))
        .FirstOrDefaultAsync(ct);
}
```

Always use `AsNoTracking()` for read-only queries. Always project to DTOs with `.Select()` — never return raw entities from queries.

### Dapper — Complex Reads

Use Dapper when LINQ cannot cleanly express the query (CTEs, window functions, cross-module joins, aggregations).

```csharp
internal sealed class GetOrderSummaryQueryHandler(
    IDbConnection connection) : IQueryHandler<GetOrderSummaryQuery, IReadOnlyList<OrderSummaryResponse>>
{
    public async Task<Result<IReadOnlyList<OrderSummaryResponse>>> Handle(
        GetOrderSummaryQuery query, CancellationToken ct)
    {
        var sql = """
            SELECT
                o.id         AS OrderId,
                o.created_at AS CreatedAt,
                o.status,
                COUNT(ol.id) AS LineCount,
                SUM(ol.unit_price * ol.quantity) AS Total
            FROM orders.orders o
            JOIN orders.order_lines ol ON ol.order_id = o.id
            WHERE o.created_at >= @From
              AND o.created_at <  @To
              AND o.deleted_at IS NULL
            GROUP BY o.id, o.created_at, o.status
            ORDER BY o.created_at DESC
            """;

        var results = await connection.QueryAsync<OrderSummaryResponse>(
            sql, new { query.From, query.To });

        return results.AsList();
    }
}
```

### Getting a Dapper Connection

Dapper uses `IDbConnection`, reusing the EF Core connection to share transaction context.

```csharp
// In module Infrastructure registration
services.AddScoped<IDbConnection>(sp =>
{
    var context = sp.GetRequiredService<OrdersDbContext>();
    return context.Database.GetDbConnection();
});
```

## EF Core Conventions in This Template

1. **No repository pattern over DbContext for queries** — repositories exist for aggregate loading/saving, not for every possible query shape
2. **`AsNoTracking()` on all read-only queries** — change tracking is never needed for reads
3. **Project to DTOs in queries** — never return `IQueryable<Entity>` or raw entities from query handlers
4. **`IEntityTypeConfiguration<T>`** — all entity configuration in separate config classes, never data annotations on entities
5. **`snake_case` columns** — enforced via `EFCore.NamingConventions` globally
6. **Soft delete via global query filter** — `DeletedAt IS NULL` applied automatically; never filter manually
7. **`Guid.CreateVersion7()` for IDs** — configured as `ValueGeneratedNever()` in EF (we assign the ID, not the DB)
8. **`VersionedJsonConverter<T>` for JSONB** — never `OwnsOne`/`ToJson()` for JSONB columns
9. **`OwnsOne` for value objects stored as flat columns** — correct and expected for `Money`, etc.

## When to Use Each

| Scenario | Use |
|----------|-----|
| Create / update / delete entity | EF Core via repository |
| Load aggregate with children | EF Core via repository (with `.Include()`) |
| Simple filtered list | EF Core with `AsNoTracking()` + `.Select()` |
| Cross-module projection | Dapper (never reference another module's DbContext) |
| Report with CTEs or window functions | Dapper |
| Aggregation (SUM, COUNT, GROUP BY) that LINQ handles poorly | Dapper |
| Bulk update/delete (10,000+ rows) | `ExecuteUpdateAsync` / `ExecuteDeleteAsync` |
| Full-text search | `FromSqlRaw()` or Dapper |

## Consequences

### Positive
- EF Core migrations manage schema evolution — no manual SQL scripts
- Change tracking handles audit fields and domain event publishing via interceptors
- Dapper gives full SQL control for complex reads without working around LINQ
- Single connection shared between EF Core and Dapper — no double connection overhead

### Negative
- Two mental models (LINQ and raw SQL)
- Dapper queries bypass EF Core's global query filters — soft-delete must be added manually in Dapper SQL
- Column naming in Dapper SQL must match `snake_case` from `EFCore.NamingConventions`

### Mitigations
- `ef-core-patterns` skill documents all EF configuration conventions
- `dapper-queries` skill documents the Dapper patterns and the `IDbConnection` registration
- Soft-delete reminder: always add `AND {table}.deleted_at IS NULL` to Dapper queries manually
