---
name: testing-event-flow
description: Use when adding event producer or event consumer integration tests - covers SpyEventBus for producer tests and cross-module outbox flushing for consumer tests
---

# Scaffold Event Flow Tests

## Concept

Event flow tests verify that the full pipeline works end-to-end: command → domain event → outbox → handler → integration event → cache update. Two patterns cover the two directions:

- **Producer tests** — verify a command raises the correct integration event with the correct payload. Uses `SpyEventBus` to capture events without dispatching them. Requires flushing the outbox (triggering the Quartz job) between the command and the assertion.
- **Consumer tests** — verify that an integration event from another module correctly updates the local cache or triggers a command. Uses a real in-memory event bus so handlers fire synchronously. Requires resetting both the source module's database and the consumer module's database to guarantee isolation.

## Sample Module Reference

> SampleOrders has complete producer and consumer test examples. Read these before writing your own.

| Pattern | File |
|---------|------|
| Event producer fixture | `src/Modules/SampleOrders/test/Integration/EventProducerTests/Abstractions/EventProducerTestFixture.cs` |
| SpyEventBus | `src/Modules/SampleOrders/test/Integration/EventProducerTests/Abstractions/SpyEventBus.cs` |
| Producer test example | `src/Modules/SampleOrders/test/Integration/EventProducerTests/OrderPlacedEventTests.cs` |
| Event consumer fixture | `src/Modules/SampleOrders/test/Integration/EventConsumerTests/Abstractions/EventConsumerTestFixture.cs` |
| Consumer test example | `src/Modules/SampleOrders/test/Integration/EventConsumerTests/SampleSales/ProductCreatedEventFlowTests.cs` |

---

## Event Producer Tests

Test that a command → domain event → integration event pipeline produces the correct event payload.

### Producer Fixture

> **Prerequisite:** The integration test project must have `AssemblyAttributes.cs` with `[assembly: CollectionBehavior(DisableTestParallelization = true)]` and the solution must have `integration.runsettings` with `<MaxCpuCount>1</MaxCpuCount>`. See the `testing-integration` skill if these don't exist yet.

```csharp
public class EventProducerTestFixture : {Module}TestFixtureBase
{
    public SpyEventBus Spy { get; } = new();

    protected override string[] GetSchemasToInclude()
        => ["{module_schema}", "messaging"];  // Must include messaging to clear outbox

    protected override void ConfigureTestServices(IServiceCollection services)
    {
        services.AddSingleton<IEventBus>(Spy);  // Replace real bus with spy
    }

    public override async Task ResetDatabaseAsync()
    {
        await base.ResetDatabaseAsync();
        Spy.Clear();
    }

    public async Task FlushOutboxAsync()
    {
        var schedulerFactory = Services.GetRequiredService<ISchedulerFactory>();
        var scheduler = await schedulerFactory.GetScheduler();
        // Job key format: "{Namespace}.{ClassName}" — must match the class's full namespace exactly
        var jobKey = new JobKey("Modules.{Module}.Infrastructure.Outbox.ProcessOutboxJob");
        await scheduler.TriggerJob(jobKey);

        await using var conn = new NpgsqlConnection(ResolvedConnectionString);
        await conn.OpenAsync();
        for (var i = 0; i < 50; i++)
        {
            await Task.Delay(100);
            await using var cmd = new NpgsqlCommand(
                "SELECT count(*) FROM messaging.outbox_messages WHERE processed_on_utc IS NULL", conn);
            var pending = (long)(await cmd.ExecuteScalarAsync())!;
            if (pending == 0) return;
        }
    }
}
```

### SpyEventBus

```csharp
public sealed class SpyEventBus : IEventBus
{
    private readonly List<IIntegrationEvent> _events = [];
    public IReadOnlyList<IIntegrationEvent> PublishedEvents => _events;

    public Task PublishAsync<T>(T integrationEvent, CancellationToken cancellationToken = default)
        where T : IIntegrationEvent
    {
        _events.Add(integrationEvent);
        return Task.CompletedTask;
    }

    public void Clear() => _events.Clear();
    public T GetSingle<T>() where T : IIntegrationEvent => (T)_events.Single(e => e is T);
    public IEnumerable<T> GetAll<T>() where T : IIntegrationEvent => _events.OfType<T>();
    public bool HasEvent<T>() where T : IIntegrationEvent => _events.Any(e => e is T);
}
```

### Producer Test Pattern

```csharp
[Fact]
public async Task {Command}_Produces{Event}_WithCorrectPayload()
{
    // Arrange — send command
    using var scope = Fixture.Services.CreateScope();
    var sender = scope.ServiceProvider.GetRequiredService<ISender>();
    var command = new {Command}(...);
    var result = await sender.Send(command);
    Assert.True(result.IsSuccess);

    // Act — flush outbox (fires domain event handlers → publishes integration event)
    await Fixture.FlushOutboxAsync();

    // Assert — SpyEventBus captured the event
    Assert.True(Fixture.Spy.HasEvent<{IntegrationEvent}>());
    var evt = Fixture.Spy.GetSingle<{IntegrationEvent}>();
    Assert.Equal("ExpectedValue", evt.SomeProperty);
    Assert.NotEqual(Guid.Empty, evt.{Entity}Id);
}
```

**For update tests:** Create → flush → `Fixture.Spy.Clear()` → update → flush → assert only the update event.

### Status-Transition Tests — Validate the Full Path First

Before writing a test that transitions an entity through multiple statuses, check the domain's `IsValidTransition` method (or equivalent state machine) for the entity. Use only valid paths — do not shortcut through states that the domain does not allow.

**Example:** For a `Shipment`, the valid path to `Delivered` is:
```
Created → ReadyForPickup → InTransit → OutForDelivery → Delivered
```
`InTransit → Delivered` directly is **not** a valid transition and will fail with an error result. Always walk the full permitted sequence before calling the final transition under test.

---

## Event Consumer Tests

Test that an integration event from Module A correctly updates Module B's cache/state.

### Consumer Fixture (Cross-Module)

```csharp
public class EventConsumerTestFixture : {ConsumerModule}TestFixtureBase
{
    private Respawner? _sourceRespawner;

    public override async Task ResetDatabaseAsync()
    {
        await base.ResetDatabaseAsync();
        await ResetSourceModuleDatabaseAsync();  // Reset source module's DB too
    }

    private async Task ResetSourceModuleDatabaseAsync()
    {
        var config = Services.GetRequiredService<IConfiguration>();
        var connStr = config["Modules:{SourceModule}:ConnectionStrings:Database"];
        await using var conn = new NpgsqlConnection(connStr);
        await conn.OpenAsync();

        _sourceRespawner ??= await Respawner.CreateAsync(conn, new RespawnerOptions
        {
            DbAdapter = DbAdapter.Postgres,
            SchemasToInclude = ["{source_schema}", "messaging"]
        });

        await _sourceRespawner.ResetAsync(conn);
    }
}
```

### Event Helpers (Source Module Commands)

```csharp
public static class {SourceModule}EventHelpers
{
    public static async Task Create{Entity}Async(
        EventConsumerTestFixture fixture,
        /* params with defaults */)
    {
        using var scope = fixture.Services.CreateScope();
        var sender = scope.ServiceProvider.GetRequiredService<ISender>();
        var command = new {SourceCommand}(...);
        var result = await sender.Send(command);
        if (result.IsFailure)
        {
            throw new InvalidOperationException($"Create failed: {result.Error}");
        }
    }

    public static async Task PublishEventsFromOutboxAsync(EventConsumerTestFixture fixture)
    {
        // Trigger source module's outbox job and poll until empty
        // (same pattern as FlushOutboxAsync in producer tests)
    }
}
```

### Consumer Test Pattern

```csharp
[Fact]
public async Task {SourceEvent}_Updates{Cache}()
{
    // Arrange — create entity in source module, flush events
    await {SourceModule}EventHelpers.Create{Entity}Async(Fixture);
    await {SourceModule}EventHelpers.PublishEventsFromOutboxAsync(Fixture);

    // Act — update in source module, flush events
    await {SourceModule}EventHelpers.Update{Entity}Async(Fixture, /* changed fields */);
    await {SourceModule}EventHelpers.PublishEventsFromOutboxAsync(Fixture);

    // Assert — consumer's cache reflects the update
    using var scope = Fixture.Services.CreateScope();
    var db = scope.ServiceProvider.GetRequiredService<{ConsumerModule}DbContext>();
    var cached = await db.Set<{Cache}>()
        .FirstOrDefaultAsync(c => c.Ref{SourceEntity}Id == expectedId);
    Assert.NotNull(cached);
    Assert.Equal("UpdatedValue", cached.UpdatedField);
}
```

---

## Key Rules

- **Producer tests** use `SpyEventBus` — captures events without dispatching them to handlers
- **Consumer tests** use the real `InMemoryEventBus` — events dispatch synchronously through handlers
- **Outbox flush** triggers the Quartz job then polls `messaging.outbox_messages` until empty (max 5 seconds)
- **Cross-module consumer tests** need a separate `Respawner` for the source module's database — reset both DBs
- **`Spy.Clear()`** between create and update phases to isolate update events from create events
- The producer fixture's `GetSchemasToInclude()` MUST include `"messaging"` — otherwise the outbox table is not reset between tests
- **Consumer fixtures** must also include `"messaging"` in `GetSchemasToInclude()` — consumer handlers write domain events to the outbox; if not cleaned, they accumulate and cause Respawn lock contention in the producer collection that runs afterward
- **Inbox interval** — `IntegrationTestFixture<T>` suppresses both outbox and inbox intervals to 3600s. If you override `ConfigureWebHost`, preserve BOTH: `Messaging:Outbox:IntervalInSeconds = 3600` AND `Messaging:Inbox:IntervalInSeconds = 3600`. The inbox job fires every 10 seconds by default and holds `FOR UPDATE` locks; Respawn's DELETE blocks for 30 seconds if the job is running when `ResetDatabaseAsync()` is called
- **Status transition tests** — always walk the full valid state path. Check the entity's `IsValidTransition` before writing test steps; skipping intermediate states causes the domain to return a failure result rather than raising the event you're testing

---

## Checklist

- [ ] `AssemblyAttributes.cs` exists with `[assembly: CollectionBehavior(DisableTestParallelization = true)]`
- [ ] `integration.runsettings` exists at solution root with `<MaxCpuCount>1</MaxCpuCount>`
- [ ] Producer fixture replaces `IEventBus` with `SpyEventBus` singleton
- [ ] Producer fixture includes `"messaging"` in `GetSchemasToInclude()`
- [ ] Consumer fixture includes `"messaging"` in `GetSchemasToInclude()`
- [ ] Both `Messaging:Outbox:IntervalInSeconds` and `Messaging:Inbox:IntervalInSeconds` are set to `"3600"` in the fixture base
- [ ] `ResetDatabaseAsync()` calls `Spy.Clear()` (producer fixture)
- [ ] `FlushOutboxAsync()` polls with timeout — does NOT just `Task.Delay`
- [ ] Consumer fixture resets BOTH consumer and source module databases
- [ ] Event helpers throw on command failure (not silently return)
- [ ] `Spy.Clear()` between setup and test action for update tests
- [ ] Consumer asserts check `Ref{SourceEntity}Id` on cache entity (not `Id`)
- [ ] Status-transition tests walk the full valid path — checked against domain `IsValidTransition`
