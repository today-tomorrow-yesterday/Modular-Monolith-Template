---
name: scaffold-integration-event
description: Use when adding a new integration event contract between modules - creates the event record, domain event handler that publishes it, and consumer handler in the target module
---

# Integration Events

## Concept

Integration events are the **only** mechanism for cross-module communication. Modules run as separate processes; there are no synchronous HTTP calls between them. Every event is a past-tense fact a module announces about its own domain.

### Two Event Shapes

Every integration event is one of two shapes. Choose before writing anything.

**Shape 1 — ECST (Fat Data)**
The publishing module carries all data consumers need so they can cache it locally. Consumers never call back to the publisher.
- Use when: another module needs a local read-copy of this data
- Consumer injects `ICacheWriteScope` + `I{Entity}CacheWriter` directly (see `cross-module-cache` skill)
- Name: `{Entity}{BusinessVerb}` — past-tense fact about data state (e.g., `OrderPlaced`, `ProductCreated`)

**Shape 2 — Process Trigger**
One module announces a fact that signals another module to act. Minimal payload — just enough for the consumer to do its job.
- Use when: completing a business process requires another module to take action
- Consumer injects `ISender` and dispatches an internal command
- Name: `{BusinessProcess}{Requested|Completed|Failed}` (e.g., `PaymentProcessingRequested`, `FulfillmentCompleted`)

### Naming Philosophy

Name events by **business intent**, not CRUD. Events are immutable facts.

| Avoid (CRUD) | Prefer (Business Intent) |
|---|---|
| `OrderCreated` | `OrderPlaced` — captures the business action |
| `ProductUpdated` | `ProductRevised` or `ProductUpdated` if no richer verb exists |
| `DoSomethingCommand` on EventBridge | `SomethingRequested` — a fact, never a command |

Acceptable to use `Created`/`Updated` only when no richer business verb exists.

---

## Sample Module Reference

> These files exist in the template's sample modules. Read them as working examples of the pattern. When you build your own domain and delete the sample modules, replace them with your domain's events.

| Example | File | Shape |
|---------|------|-------|
| `ProductCreatedIntegrationEvent` | `src/Modules/SampleSales/IntegrationEvents/ProductCreatedIntegrationEvent.cs` | ECST |
| `ProductUpdatedIntegrationEvent` | `src/Modules/SampleSales/IntegrationEvents/ProductUpdatedIntegrationEvent.cs` | ECST |
| `OrderPlacedIntegrationEvent` | `src/Modules/SampleOrders/IntegrationEvents/OrderPlacedIntegrationEvent.cs` | ECST |
| `OrderStatusChangedIntegrationEvent` | `src/Modules/SampleOrders/IntegrationEvents/OrderStatusChangedIntegrationEvent.cs` | ECST |
| Producer handler | `src/Modules/SampleSales/Application/Products/EventHandlers/` | — |
| ECST consumer handler | `src/Modules/SampleOrders/Presentation/IntegrationEvents/` | ECST |

---

## Rules (Non-Negotiable)

1. **Use `Guid {EntityName}Id`** in integration events — e.g., `CustomerId`, `ProductId`
2. **Naming:** `[EventDetailType("mt.{sourceModule}.{camelCaseEventName}")]`
3. **Base:** extends `IntegrationEvent(Id, OccurredOnUtc)`
4. **Remove/delete events** carry ONLY the Guid identity — lean payload
5. **Add/change events** carry the full state snapshot consumers need for caching
6. **No "Ref" prefix** in event properties — Ref is internal domain naming
7. **Use `Guid.CreateVersion7()`** for the event `Id` — never `Guid.NewGuid()`

---

## Templates

### Integration Event Record

**File:** `src/Modules/{SourceModule}/IntegrationEvents/{EventName}IntegrationEvent.cs`

**State event (ECST — carries full data):**
```csharp
using ModularTemplate.Application.EventBus;

namespace Modules.{SourceModule}.IntegrationEvents;

[EventDetailType("mt.{sourceModule}.{camelCaseEventName}")]
public sealed record {EventName}IntegrationEvent(
    Guid Id,
    DateTime OccurredOnUtc,
    Guid {EntityName}Id,              // e.g., AccountId, InvoiceId
    string Field1,                    // all state consumers need — no Ref prefix
    decimal Field2
) : IntegrationEvent(Id, OccurredOnUtc);
```

**Remove event (lean — Id only):**
```csharp
[EventDetailType("mt.{sourceModule}.{camelCaseEventName}")]
public sealed record {EventName}IntegrationEvent(
    Guid Id,
    DateTime OccurredOnUtc,
    Guid {EntityName}Id) : IntegrationEvent(Id, OccurredOnUtc);
```

---

### Domain Event Handler (Producer)

**File:** `src/Modules/{SourceModule}/Application/{Feature}/EventHandlers/{DomainEvent}Handler.cs`

> `domainEvent.EntityId` is set automatically by the `Raise()` infrastructure — it equals the raising entity's `Id`. Never set it manually.

**For Add/Revise events (loads full entity from DB before publishing):**
```csharp
internal sealed class {DomainEvent}Handler(
    I{Entity}Repository repository,
    IEventBus eventBus,
    IDateTimeProvider dateTimeProvider) : DomainEventHandler<{DomainEvent}>
{
    public override async Task Handle(
        {DomainEvent} domainEvent,
        CancellationToken cancellationToken = default)
    {
        var entity = await repository.GetByIdAsync(domainEvent.EntityId, cancellationToken);
        if (entity is null) return;

        await eventBus.PublishAsync(
            new {EventName}IntegrationEvent(
                Guid.CreateVersion7(),
                dateTimeProvider.UtcNow,
                entity.Id,
                entity.Field1,        // map entity → event properties
                entity.Field2
            ),
            cancellationToken);
    }
}
```

**For Remove events (entity may be gone — reads Id directly from domain event):**
```csharp
internal sealed class {DomainEvent}Handler(
    IEventBus eventBus,
    IDateTimeProvider dateTimeProvider) : DomainEventHandler<{DomainEvent}>
{
    public override async Task Handle(
        {DomainEvent} domainEvent,
        CancellationToken cancellationToken = default)
    {
        await eventBus.PublishAsync(
            new {EventName}IntegrationEvent(
                Guid.CreateVersion7(),
                dateTimeProvider.UtcNow,
                domainEvent.EntityId),
            cancellationToken);
    }
}
```

---

### Consumer Handler (Target Module)

**File:** `src/Modules/{TargetModule}/Presentation/IntegrationEvents/{SourceModule}/{EventName}IntegrationEventHandler.cs`

The injection pattern depends on the event shape:

**ECST consumer — updates a local cache projection:**
```csharp
internal sealed class {EventName}IntegrationEventHandler(
    ICacheWriteScope cacheWriteScope,
    I{SourceEntity}CacheWriter cacheWriter,
    IDateTimeProvider dateTimeProvider,
    ILogger<{EventName}IntegrationEventHandler> logger)
    : IntegrationEventHandler<{EventName}IntegrationEvent>
{
    public override async Task HandleAsync(
        {EventName}IntegrationEvent integrationEvent,
        CancellationToken cancellationToken = default)
    {
        using var _ = cacheWriteScope.AllowWrites();

        logger.LogInformation(
            "Processing {EventName}: {EntityName}Id={Id}",
            integrationEvent.{EntityName}Id);

        var cache = new {SourceEntity}Cache
        {
            Ref{SourceEntity}Id = integrationEvent.{EntityName}Id,
            Field1 = integrationEvent.Field1,     // map event → cache fields
            Field2 = integrationEvent.Field2,
            LastSyncedAtUtc = dateTimeProvider.UtcNow
        };

        await cacheWriter.UpsertAsync(cache, cancellationToken);
    }
}
```

**Process Trigger consumer — dispatches an internal command:**
```csharp
internal sealed class {EventName}IntegrationEventHandler(
    ISender sender,
    ILogger<{EventName}IntegrationEventHandler> logger)
    : IntegrationEventHandler<{EventName}IntegrationEvent>
{
    public override async Task HandleAsync(
        {EventName}IntegrationEvent integrationEvent,
        CancellationToken cancellationToken = default)
    {
        logger.LogInformation(
            "Processing {EventName}: {EntityName}Id={Id}",
            integrationEvent.{EntityName}Id);

        await sender.Send(
            new {InternalCommand}(integrationEvent.{EntityName}Id /* map fields */),
            cancellationToken);
    }
}
```

**Log levels:** `LogInformation` for add/change events · `LogWarning` for remove/delete events

---

## Naming Convention Pattern

Apply this pattern to your domain's module names:

| Your Module | Your Entity | Event Name | Detail Type Attribute |
|---|---|---|---|
| `{YourModule}` | `{Entity}` | `{Entity}{BusinessVerb}` | `mt.{camelCaseModule}.{camelCaseEvent}` |

**Sample module examples (for reference while they exist):**

| Module | Entity | Event | Detail Type |
|---|---|---|---|
| SampleOrders | Order | OrderPlaced | `mt.sampleOrders.orderPlaced` |
| SampleOrders | Order | OrderStatusChanged | `mt.sampleOrders.orderStatusChanged` |
| SampleSales | Product | ProductCreated | `mt.sampleSales.productCreated` |
| SampleSales | Product | ProductUpdated | `mt.sampleSales.productUpdated` |

---

## Checklist

- [ ] Chose the right shape — ECST (fat data, cache consumer) or Process Trigger (action, command dispatch)
- [ ] Event record has `Guid {EntityName}Id` — no "Ref" prefix
- [ ] `[EventDetailType("mt.{module}.{camelCase}")]` attribute present
- [ ] Remove events carry ONLY the Guid
- [ ] Producer handler uses `Guid.CreateVersion7()` for the event Id
- [ ] Producer handler maps `entity.Id` for add/revise; `domainEvent.EntityId` for remove
- [ ] ECST consumer uses `ICacheWriteScope.AllowWrites()` + `ICacheWriter` directly
- [ ] Process Trigger consumer uses `ISender` + internal command
- [ ] Log level: `LogInformation` for add/change, `LogWarning` for remove
