---
name: testing-integration
description: Use when adding integration tests for endpoints or commands - creates test fixture, test base, collection, and test class following the project's WebApplicationFactory + Respawner + Testcontainers patterns
---

# Scaffold Integration Test

## Concept

Integration tests in this template use `WebApplicationFactory<Program>` to spin up the full application, `Respawner` to reset database state between test runs, and xUnit collection fixtures to share the expensive app startup across tests. The key design decision: endpoint tests do NOT reset the database before each test — they only clean up data they created, using targeted deletes by ID. This avoids destroying shared reference data. Only event producer/consumer tests use full database resets because they need complete isolation.

## Sample Module Reference

> SampleOrders has a complete integration test setup. Read these before writing your own module's tests.

| What | File |
|------|------|
| Fixture base | `src/Modules/SampleOrders/test/Integration/Shared/SampleOrdersTestFixtureBase.cs` |
| Endpoint fixture | `src/Modules/SampleOrders/test/Integration/EndpointTests/Abstractions/SampleOrdersEndpointTestFixture.cs` |
| Endpoint test base | `src/Modules/SampleOrders/test/Integration/EndpointTests/Abstractions/SampleOrdersEndpointTestBase.cs` |
| Collection definition | `src/Modules/SampleOrders/test/Integration/EndpointTests/Abstractions/IntegrationTestCollection.cs` |
| Endpoint test example | `src/Modules/SampleOrders/test/Integration/EndpointTests/Orders/GetOrderTests.cs` |

> **Note:** Verify these reference files exist on disk before relying on them. If SampleOrders integration tests have not been created yet, use the SampleShipments integration tests as the reference instead.

---

## One-Time Solution Setup

These files must exist at the solution root before running integration tests across multiple modules. Create them once; they apply to every module.

### `integration.runsettings`

```xml
<?xml version="1.0" encoding="utf-8"?>
<RunSettings>
  <RunConfiguration>
    <!-- Run one test assembly at a time. Integration test assemblies share a database,
         so running multiple WebApplicationFactory instances in parallel causes lock
         contention on Respawn resets and Quartz job execution. -->
    <MaxCpuCount>1</MaxCpuCount>
  </RunConfiguration>
</RunSettings>
```

Run integration tests with: `dotnet test --filter "FullyQualifiedName~Integration" --settings integration.runsettings`

---

## Test Project Structure

Each module has up to 3 test projects under `src/Modules/{Module}/test/`:

```
test/
  Application.Tests/           # Unit tests (NSubstitute mocks, no DB)
  Integration/
    Shared/                    # Shared fixture base
      {Module}TestFixtureBase.cs
    EndpointTests/             # HTTP endpoint tests
      Abstractions/
        {Module}EndpointTestFixture.cs
        {Module}EndpointTestBase.cs
        IntegrationTestCollection.cs
      {Feature}/
        {Test}Tests.cs
    EventProducerTests/        # Domain event → integration event tests
      Abstractions/
        EventProducerTestFixture.cs
        EventProducerTestBase.cs
        SpyEventBus.cs
    EventConsumerTests/        # Integration event → cache/command tests
      Abstractions/
        EventConsumerTestFixture.cs
        EventConsumerTestBase.cs
      {SourceModule}/
        {Event}EventFlowTests.cs
        {Event}EventHelpers.cs
```

---

## Assembly-Level Parallelism Guard

**File:** `test/Integration/AssemblyAttributes.cs`

Every integration test project **must** have this file. Without it, xUnit runs test collections in parallel within the assembly; one collection's `Respawn` reset deletes data needed by another collection's in-flight test.

```csharp
using Xunit;

// All integration tests in this assembly share the same database instance.
// Disable parallel collection execution to prevent Respawn resets from one
// collection interfering with another collection's in-flight tests.
[assembly: CollectionBehavior(DisableTestParallelization = true)]
```

---

## Shared Fixture Base

**File:** `test/Integration/Shared/{Module}TestFixtureBase.cs`

> **Always extend `IntegrationTestFixture<Program>`** (found in `src/Common/test/IntegrationTests/IntegrationTestFixture.cs`), never `WebApplicationFactory<Program>` directly. If `IntegrationTestFixture<T>` does not exist in the Common project, search for it before implementing fixture infrastructure from scratch.

```csharp
public class {Module}TestFixtureBase : IntegrationTestFixture<Program>
{
    protected override string ResolveConnectionString(IConfiguration configuration)
        => configuration["Modules:{Module}:ConnectionStrings:Database"]
           ?? throw new InvalidOperationException("Missing {Module} connection string");

    protected override string[] GetSchemasToInclude()
        => ["{module_schema}"];  // e.g., "orders", "billing", "cache"

    // Override SeedReferenceDataAsync() if module needs reference data seeded at startup
}
```

> **Note:** `IntegrationTestFixture<T>` suppresses both the outbox and inbox Quartz intervals to 3600 seconds. This prevents either job from auto-firing between tests and holding `FOR UPDATE` locks when Respawn issues its `DELETE` statements. If your module overrides `ConfigureWebHost`, make sure both settings are preserved:
>
> ```csharp
> builder.UseSetting("Messaging:Outbox:IntervalInSeconds", "3600");
> builder.UseSetting("Messaging:Inbox:IntervalInSeconds", "3600");
> ```
>
> Omitting the inbox interval leaves the default (10 seconds). After ~10 seconds of test collection startup, the inbox job fires on a background thread and holds `FOR UPDATE` locks on `messaging.inbox_messages`. Any test that calls `ResetDatabaseAsync()` at that moment will block for 30 seconds and time out.

---

## Endpoint Test Fixture

**File:** `test/Integration/EndpointTests/Abstractions/{Module}EndpointTestFixture.cs`
```csharp
public class {Module}EndpointTestFixture : {Module}TestFixtureBase;
```

Add helper methods here for seeding cross-module cache entries that tests depend on.

---

## Endpoint Test Base

**File:** `test/Integration/EndpointTests/Abstractions/{Module}EndpointTestBase.cs`
```csharp
[Collection("{Module}Endpoint")]
public abstract class {Module}EndpointTestBase(
    {Module}EndpointTestFixture fixture) : IAsyncLifetime
{
    protected readonly {Module}EndpointTestFixture Fixture = fixture;
    protected readonly HttpClient Client = fixture.CreateClient();

    // InitializeAsync does NOT reset the database — reference data is seeded once
    // at collection startup. Resetting here would destroy shared reference data
    // and affect all tests in the collection.
    public Task InitializeAsync() => Task.CompletedTask;

    public async Task DisposeAsync()
    {
        await CleanupTestDataAsync();
        Client.Dispose();
    }

    // Override to delete only the data this test created.
    // Use raw SQL or DbContext to target specific rows by ID.
    // Do NOT truncate entire tables — that destroys shared reference data.
    protected virtual Task CleanupTestDataAsync() => Task.CompletedTask;
}
```

---

## Collection Definition

**File:** `test/Integration/EndpointTests/Abstractions/IntegrationTestCollection.cs`
```csharp
[CollectionDefinition("{Module}Endpoint")]
public sealed class {Module}EndpointTestCollection
    : ICollectionFixture<{Module}EndpointTestFixture>;
```

---

## Endpoint Test Pattern

```csharp
public class Get{Entity}Tests({Module}EndpointTestFixture fixture)
    : {Module}EndpointTestBase(fixture)
{
    [Fact]
    public async Task Should_Return{Entity}_When{Entity}Exists()
    {
        // Arrange — create entity via command (never direct DB insert)
        using var scope = Fixture.Services.CreateScope();
        var sender = scope.ServiceProvider.GetRequiredService<ISender>();
        var result = await sender.Send(new Create{Entity}Command(...));
        Assert.True(result.IsSuccess);

        var db = scope.ServiceProvider.GetRequiredService<{Module}DbContext>();
        var entity = await db.Set<{Entity}>().FirstAsync(...);

        // Act
        var response = await Client.GetAsync($"/api/v1/{route}/{entity.Id}");
        var body = await response.Content.ReadFromJsonAsync<ApiEnvelope<{Response}>>();

        // Assert
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.NotNull(body?.Data);
        Assert.Equal(entity.Id, body.Data.Id);
    }

    [Fact]
    public async Task Should_ReturnNotFound_When{Entity}DoesNotExist()
    {
        var response = await Client.GetAsync($"/api/v1/{route}/{Guid.CreateVersion7()}");
        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
    }
}
```

---

## Key Patterns

- **Arrange via commands** — never insert directly into DB, always go through the command pipeline
- **Faker for test values** — use `Bogus.Faker` to generate realistic test data values. `BaseIntegrationTest` exposes `protected static readonly Faker Faker = new()`. Use it for command inputs.
- **HttpAssert helpers** — use `HttpAssert` for cleaner assertions with response body in failure messages:
  ```csharp
  // Assert status + deserialize body in one call
  await HttpAssert.IsCreatedAsync<Guid>(response);         // asserts 201, returns T from ApiEnvelope<T>.Data
  await HttpAssert.IsOkAsync<ShipmentResponse>(response);  // asserts 200, returns T from ApiEnvelope<T>.Data
  await HttpAssert.IsOkAsync(response);                    // asserts 200, no body needed
  ```
- **Cache seeding** — use `ICacheWriteScope.AllowWrites()` in a `using` block to bypass cache write guards
- **No per-test reset** — endpoint test bases do NOT call `ResetDatabaseAsync()` in `InitializeAsync()`
- **Targeted cleanup in `DisposeAsync`** — override `CleanupTestDataAsync()` to delete only what the test created, tracked by ID
- **`ResetDatabaseAsync()` is reserved** for event producer/consumer tests that require full isolation

---

## Reference Data Seeding

Reference data is seeded **once at collection startup** via `SeedReferenceDataAsync` on the fixture base. Use fixed deterministic GUIDs and idempotent checks so seeding is safe on dev databases that already have data.

```csharp
protected override async Task SeedReferenceDataAsync(IServiceScope scope)
{
    var db = scope.ServiceProvider.GetRequiredService<{Module}DbContext>();
    var cacheScope = scope.ServiceProvider.GetRequiredService<ICacheWriteScope>();

    using (cacheScope.AllowWrites())
    {
        var fixedId = new Guid("00000000-0000-0000-0000-000000000001"); // deterministic test ID
        if (!await db.Set<{ReferenceEntity}Cache>().AnyAsync(x => x.Id == fixedId))
        {
            db.Set<{ReferenceEntity}Cache>().Add(new {ReferenceEntity}Cache
            {
                Id = fixedId,
                Ref{ReferenceEntity}Id = new Guid("00000000-0000-0000-0000-000000000001"),
                // ... seed fields
                LastSyncedAtUtc = DateTime.UtcNow
            });
            await db.SaveChangesAsync();
        }
    }
}
```

---

## Tracking and Cleaning Up Test Data

```csharp
public class Create{Entity}Tests({Module}EndpointTestFixture fixture)
    : {Module}EndpointTestBase(fixture)
{
    private readonly List<Guid> _created{Entity}Ids = [];

    protected override async Task CleanupTestDataAsync()
    {
        if (_created{Entity}Ids.Count == 0) return;

        await using var connection = new NpgsqlConnection(Fixture.ResolvedConnectionString);
        await connection.OpenAsync();
        // DELETE cascades to children
        await connection.ExecuteAsync(
            $"DELETE FROM {schema}.{entities} WHERE id = ANY(@ids)",
            new { ids = _created{Entity}Ids.ToArray() });
    }

    [Fact]
    public async Task Should_Create{Entity}()
    {
        // Act
        var response = await Client.PostAsJsonAsync("/api/v1/{route}", request);
        var id = await HttpAssert.IsCreatedAsync<Guid>(response);
        _created{Entity}Ids.Add(id); // Track for cleanup

        // Assert
        Assert.NotEqual(Guid.Empty, id);
    }
}
```

---

## Consumer Test Fixture — Schema Cleanup

When writing consumer tests (integration event handlers), the consumer fixture's `GetSchemasToInclude()` **must include `"messaging"`**:

```csharp
public class ConsumerTestFixture : {Module}TestFixtureBase
{
    protected override string[] GetSchemasToInclude()
        => ["{module_schema}", "cache", "messaging"];  // messaging is required
}
```

**Why:** Consumer test handlers call `SaveChangesAsync()`, which writes domain events to `messaging.outbox_messages` via the EF interceptor. Without `"messaging"` in Respawn's scope, those rows accumulate across tests. When the event producer test fixture starts afterward, its Quartz job fires at T=0 and processes the leftover messages. If the job's transaction is still open when any subsequent test calls `ResetDatabaseAsync()`, the Respawn `DELETE` blocks for 30 seconds (Npgsql statement timeout).

---

## Checklist

- [ ] `AssemblyAttributes.cs` exists in the integration test project with `[assembly: CollectionBehavior(DisableTestParallelization = true)]`
- [ ] `integration.runsettings` exists at solution root with `<MaxCpuCount>1</MaxCpuCount>`
- [ ] Fixture inherits from `IntegrationTestFixture<Program>` (not `WebApplicationFactory` directly)
- [ ] `GetSchemasToInclude()` returns correct schemas for Respawner
- [ ] Consumer fixtures include `"messaging"` in `GetSchemasToInclude()`
- [ ] Both `Messaging:Outbox:IntervalInSeconds` and `Messaging:Inbox:IntervalInSeconds` set to `"3600"` in fixture
- [ ] Test base `InitializeAsync()` returns `Task.CompletedTask` — does NOT call `ResetDatabaseAsync()`
- [ ] Test base `DisposeAsync()` calls `CleanupTestDataAsync()` before disposing the client
- [ ] Test cases override `CleanupTestDataAsync()` to delete only their created entities by ID
- [ ] Reference data uses fixed deterministic GUIDs with `AnyAsync` idempotency checks
- [ ] Collection definition matches `[Collection("...")]` attribute on test base
- [ ] Arrange via commands, not direct DB inserts
- [ ] Response asserts use `ApiEnvelope<T>` deserialization
- [ ] `HttpAssert` provides generic `IsCreatedAsync<T>` and `IsOkAsync<T>` overloads that assert status and deserialize `ApiEnvelope<T>.Data`, returning `T` with the response body in the failure message
- [ ] Cache seeding uses `ICacheWriteScope.AllowWrites()`
