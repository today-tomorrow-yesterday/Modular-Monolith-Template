---
name: scaffold-integration-test
description: Use when adding integration tests for endpoints or commands - creates test fixture, test base, collection, and test class following the project's WebApplicationFactory + Respawner + Testcontainers patterns
---

# Scaffold Integration Test

Creates integration tests using the project's established patterns: WebApplicationFactory, Respawner for DB reset, xUnit collection fixtures, and progressive test arrangement.

## Test Project Structure

Each module has up to 3 test projects under `src/Modules/{Module}/test/`:

```
test/
  Application.Tests/           # Unit tests (NSubstitute mocks, no DB)
  Integration/
    Shared/                    # Shared fixture base, fakes
      {Module}TestFixtureBase.cs
      Fake{Adapter}.cs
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

## Shared Fixture Base

**File:** `test/Integration/Shared/{Module}TestFixtureBase.cs`

```csharp
public class {Module}TestFixtureBase : IntegrationTestFixture<Program>
{
    public const int TestHomeCenterNumber = 100;

    protected override string ResolveConnectionString(IConfiguration configuration)
        => configuration["Modules:{Module}:ConnectionStrings:Database"]
           ?? throw new InvalidOperationException("Missing {Module} connection string");

    protected override string[] GetSchemasToInclude()
        => ["{module_schema}"];  // e.g., "customers", "sales", "packages", "cache"

    // Override SeedReferenceDataAsync() if module needs post-reset seeding
}
```

## Endpoint Test Fixture

**File:** `test/Integration/EndpointTests/Abstractions/{Module}EndpointTestFixture.cs`
```csharp
public class {Module}EndpointTestFixture : {Module}TestFixtureBase;
```

Add helper methods for seeding test data (cache entries, reference data).

## Endpoint Test Base

**File:** `test/Integration/EndpointTests/Abstractions/{Module}EndpointTestBase.cs`
```csharp
[Collection("{Module}Endpoint")]
public abstract class {Module}EndpointTestBase(
    {Module}EndpointTestFixture fixture) : IAsyncLifetime
{
    protected readonly {Module}EndpointTestFixture Fixture = fixture;
    protected readonly HttpClient Client = fixture.CreateClient();
    protected static int TestHomeCenterNumber => {Module}EndpointTestFixture.TestHomeCenterNumber;

    // InitializeAsync does NOT reset the database — reference data is seeded once
    // at collection startup in SeedReferenceDataAsync. Resetting here would wipe
    // shared reference data and affect all tests in the collection.
    public Task InitializeAsync() => Task.CompletedTask;

    public async Task DisposeAsync()
    {
        await CleanupTestDataAsync();
        Client.Dispose();
    }

    // Override to delete only the data this test created.
    // Use raw SQL or DbContext to target specific rows by ID.
    // Do NOT truncate entire tables — that wipes shared reference data.
    protected virtual Task CleanupTestDataAsync() => Task.CompletedTask;
}
```

## Collection Definition

**File:** `test/Integration/EndpointTests/Abstractions/IntegrationTestCollection.cs`
```csharp
[CollectionDefinition("{Module}Endpoint")]
public sealed class {Module}EndpointTestCollection
    : ICollectionFixture<{Module}EndpointTestFixture>;
```

## Endpoint Test Pattern

```csharp
public class Get{Entity}Tests({Module}EndpointTestFixture fixture)
    : {Module}EndpointTestBase(fixture)
{
    [Fact]
    public async Task Should_Return{Entity}_When{Entity}Exists()
    {
        // Arrange — create entity via command (not direct DB insert)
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

## Key Patterns

- **Arrange via commands** — never insert directly into DB, always go through the command pipeline
- **Faker for test values** — use `Bogus.Faker` to generate realistic test data values (names, emails, numbers). `BaseIntegrationTest` exposes `protected static readonly Faker Faker = new()`. Use it for command inputs, not for DB seeding.
- **HttpAssert helpers** — use `HttpAssert.IsOkAsync(response)`, `HttpAssert.IsCreatedAsync(response)` for cleaner assertions with response body in failure messages
- **Cache seeding** — use `ICacheWriteScope.AllowWrites()` in a `using` block to bypass cache write guards
- **Progressive arrangement** — for complex tests, use helper methods that build up state incrementally (e.g., create customer → place order → add lines)
- **No per-test reset** — endpoint test bases do NOT call `ResetDatabaseAsync()` in `InitializeAsync()`. Respawn-truncating all schemas before every test destroys shared reference data and is destructive to any dev database the tests run against.
- **Targeted cleanup in `DisposeAsync`** — override `CleanupTestDataAsync()` to delete only what the test created. Track created entity IDs in a list and delete by ID. DB cascades handle children.
- **`ResetDatabaseAsync()` is reserved** for event producer/consumer tests that require full isolation (they don't share reference data with endpoint tests).
- **Collection fixtures** — share the WebApplicationFactory across tests in the same collection (single app startup)

## Reference Data Seeding

Reference data is seeded **once at collection startup** via `SeedReferenceDataAsync` on the fixture base, which is called from `IntegrationTestFixture.InitializeAsync`. Use fixed deterministic GUIDs and idempotent checks so seeding is safe against dev databases that already have data.

```csharp
protected override async Task SeedReferenceDataAsync(IServiceScope scope)
{
    var db = scope.ServiceProvider.GetRequiredService<{Module}DbContext>();
    var cacheScope = scope.ServiceProvider.GetRequiredService<ICacheWriteScope>();

    using (cacheScope.AllowWrites())
    {
        // Use fixed GUIDs — idempotent check prevents duplicates on re-run
        if (!await db.Set<LocationCache>().AnyAsync(x => x.Id == TestHomeCenterId))
        {
            db.Set<LocationCache>().Add(
                LocationCache.CreateHomeCenter(TestHomeCenterNumber, "Test HC", "TN", "37801", true));
            await db.SaveChangesAsync();
        }
    }
}
```

**Pattern for tracking and cleaning up test-created data:**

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
        ...
    }
}
```

## Checklist

- [ ] Fixture inherits from `IntegrationTestFixture<Program>` (not WebApplicationFactory directly)
- [ ] `GetSchemasToInclude()` returns correct schemas for Respawner
- [ ] Test base `InitializeAsync()` returns `Task.CompletedTask` — does NOT call `ResetDatabaseAsync()`
- [ ] Test base `DisposeAsync()` calls `CleanupTestDataAsync()` before disposing the client
- [ ] Test cases override `CleanupTestDataAsync()` to delete only their created entities by ID
- [ ] Reference data uses fixed deterministic GUIDs with `AnyAsync` idempotency checks
- [ ] Collection definition matches `[Collection("...")]` attribute on test base
- [ ] Arrange via commands, not direct DB inserts
- [ ] Response asserts use `ApiEnvelope<T>` deserialization
- [ ] Cache seeding uses `ICacheWriteScope.AllowWrites()`
