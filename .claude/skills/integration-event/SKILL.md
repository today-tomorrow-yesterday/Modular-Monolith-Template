---
name: scaffold-integration-event
description: Use when adding a new integration event contract between modules - creates the event record, domain event handler that publishes it, and consumer handler in the target module
---

# Scaffold Integration Event

Creates a complete integration event pipeline: domain event → handler → integration event → consumer handler in target module.

## Rules (Non-Negotiable)

1. **Use `Guid {EntityName}Id`** in integration events — e.g., `CustomerId`, `ProductId`
2. **Naming:** `[EventDetailType("mt.{sourceModule}.{camelCaseEventName}")]`
3. **Base:** extends `IntegrationEvent(Id, OccurredOnUtc)`
4. **Remove/delete events** carry ONLY the Guid identity — lean payload
5. **Add/change events** carry the full state snapshot consumers need for caching
6. **No "Ref" prefix** in event properties — Ref is internal domain naming

## Integration Event Record

**File:** `src/Modules/{SourceModule}/IntegrationEvents/{EventName}IntegrationEvent.cs`

### State event (Added, Changed, Revised):
```csharp
using ModularTemplate.Application.EventBus;

namespace Modules.{SourceModule}.IntegrationEvents;

[EventDetailType("mt.{sourceModule}.{camelCaseEventName}")]
public sealed record {EventName}IntegrationEvent(
    Guid Id,
    DateTime OccurredOnUtc,
    Guid {EntityName}Id,              // e.g., CustomerId, ProductId
    // ... state fields the consumer needs (no Ref prefix)
) : IntegrationEvent(Id, OccurredOnUtc);
```

### Remove event (lean):
```csharp
[EventDetailType("mt.{sourceModule}.{camelCaseEventName}")]
public sealed record {EventName}IntegrationEvent(
    Guid Id,
    DateTime OccurredOnUtc,
    Guid {EntityName}Id) : IntegrationEvent(Id, OccurredOnUtc);
```

## Domain Event Handler (Producer)

**File:** `src/Modules/{SourceModule}/Application/{Feature}/EventHandlers/{DomainEvent}Handler.cs`

### For Add/Revise events (loads entity from DB):

> **Note:** `domainEvent.EntityId` is set automatically by the `Raise()` infrastructure — it equals the raising entity's `Id`. Never set it manually in the domain event record constructor.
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
                // ... map entity properties
            ),
            cancellationToken);
    }
}
```

### For Remove events (reads Id from domain event):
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
                domainEvent.Id),
            cancellationToken);
    }
}
```

## Consumer Handler (Target Module)

**File:** `src/Modules/{TargetModule}/Presentation/IntegrationEvents/{SourceModule}/{EventName}IntegrationEventHandler.cs`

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
        logger.Log{Level}(
            "Processing {EventName}: {Entity}Id={Id}",
            integrationEvent.{EntityName}Id);

        await sender.Send(
            new {Command}(/* map event properties */),
            cancellationToken);
    }
}
```

**Log levels:**
- `LogInformation` for add/create/change events
- `LogWarning` for remove/delete events

## Naming Convention Reference

| Source Module | Entity | Event | Detail Type |
|---|---|---|---|
| SampleOrders | Order | OrderPlaced | `mt.sampleOrders.orderPlaced` |
| SampleOrders | Order | OrderStatusChanged | `mt.sampleOrders.orderStatusChanged` |
| SampleSales | Product | ProductCreated | `mt.sampleSales.productCreated` |
| SampleSales | Product | ProductUpdated | `mt.sampleSales.productUpdated` |

## Checklist

- [ ] Event record has `Guid {EntityName}Id`
- [ ] `[EventDetailType("mt.{module}.{camelCase}")]` attribute present
- [ ] Remove events carry ONLY the Guid
- [ ] Producer handler maps `entity.Id` for add/revise events
- [ ] Producer handler reads `domainEvent.Id` for remove events
- [ ] Consumer handler logs at appropriate level (Info for add, Warning for remove)
- [ ] No "Ref" prefix on event properties
