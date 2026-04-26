---
name: logging-observability
description: Use when adding logging to handlers, event processors, or infrastructure components - covers structured logging patterns, log levels, and correlation
---

# Logging & Observability

## Concept

All logging uses `ILogger<T>` via primary constructor injection with structured placeholders — never string interpolation. Structured placeholders preserve the property name in log aggregation systems (Datadog, Seq, etc.), enabling filtering by `{EntityId}` or `{EventType}`. The pattern is consistent: event handlers log on entry with event type + identity, remove events log at Warning, and sensitive data never appears in logs.

## Sample Module Reference

> These files show the logging patterns in practice across integration event handlers and command handlers.

| Pattern | File |
|---------|------|
| Integration event handler logging | `src/Modules/SampleOrders/Presentation/IntegrationEvents/ProductCreatedIntegrationEventHandler.cs` |
| Domain event handler | `src/Modules/SampleOrders/Application/Orders/Events/OrderPlacedDomainEventHandler.cs` |
| Outbox/inbox job logging | `src/Common/Infrastructure/Outbox/Job/ProcessOutboxJobBase.cs` |

---

## Structured Logging with Microsoft.Extensions.Logging

This project uses `ILogger<T>` via dependency injection. All log messages use structured logging with named placeholders — never string interpolation.

### Correct

```csharp
logger.LogInformation(
    "Processing {EventName}: {EntityName}Id={EntityId}, Name={Name}",
    nameof({EventName}IntegrationEvent),
    integrationEvent.{EntityName}Id,
    integrationEvent.Name);
```

### Wrong

```csharp
// DON'T: string interpolation loses structure
logger.LogInformation($"Processing ProductCreated: {integrationEvent.ProductId}");

// DON'T: concatenation
logger.LogInformation("Processing ProductCreated: " + integrationEvent.ProductId);
```

---

## Log Levels

| Level | When to Use | Example |
|-------|-------------|---------|
| `LogDebug` | Detailed diagnostic info, disabled in production | Query parameters, cache hits/misses |
| `LogInformation` | Normal operations completing successfully | "Processing {EventName}", "Entity created" |
| `LogWarning` | Something unexpected but recoverable | "Cache not found for update, skipping", remove events, retries |
| `LogError` | Operation failed, needs attention | Unhandled exceptions, external service failures |
| `LogCritical` | Application-level failure | Startup failures, data corruption |

---

## Patterns by Layer

### Integration Event Handlers

```csharp
// ADD/CREATE events → LogInformation
logger.LogInformation(
    "Processing {EventType}: {EntityName}Id={EntityId}",
    nameof({SourceEntity}CreatedIntegrationEvent),
    integrationEvent.{EntityName}Id);

// REMOVE/DELETE events → LogWarning (data loss, needs visibility)
logger.LogWarning(
    "Processing {EventType}: {EntityName}Id={EntityId}",
    nameof({SourceEntity}RemovedIntegrationEvent),
    integrationEvent.{EntityName}Id);

// Cache miss during update → LogWarning
logger.LogWarning(
    "{EntityName}Cache not found for {EntityName}Id={EntityId}. Update skipped.",
    nameof({SourceEntity}Cache),
    integrationEvent.{EntityName}Id);
```

**Sample module examples** (from `ProductCreatedIntegrationEventHandler` and `OrderPlacedDomainEventHandler`):
```csharp
// ECST cache handler — SampleOrders receiving ProductCreated from SampleSales
logger.LogInformation(
    "Processing ProductCreated: ProductId={ProductId}, Name={Name}",
    integrationEvent.ProductId,
    integrationEvent.Name);

// Domain event handler — SampleOrders after order is placed
logger.LogInformation(
    "Processing OrderPlaced: OrderId={OrderId}",
    domainEvent.EntityId);
```

### Domain Event Handlers

Domain event handlers that publish integration events **must** log the event being processed and which integration event is being published.

```csharp
internal sealed class {Entity}StatusChangedDomainEventHandler(
    I{Entity}Repository repository,
    IEventBus eventBus,
    IDateTimeProvider dateTimeProvider,
    ILogger<{Entity}StatusChangedDomainEventHandler> logger)
    : DomainEventHandler<{Entity}StatusChangedDomainEvent>
{
    public override async Task Handle(
        {Entity}StatusChangedDomainEvent domainEvent,
        CancellationToken cancellationToken = default)
    {
        logger.LogInformation(
            "Processing {EventType}: {Entity}Id={EntityId}, NewStatus={NewStatus}",
            nameof({Entity}StatusChangedDomainEvent),
            domainEvent.EntityId,
            domainEvent.NewStatus);

        // ... load entity, publish integration event ...

        logger.LogInformation(
            "Published {IntegrationEvent}: {Entity}Id={EntityId}",
            nameof({Entity}DispatchedIntegrationEvent),
            domainEvent.EntityId);
    }
}
```

### Command Handlers

Generally don't log — let the integration event handler or endpoint log instead. Exception: long-running operations or operations with notable side effects.

```csharp
// Only when there's something worth tracking beyond the entry log
logger.LogInformation(
    "{Entity} {EntityId} status changed: {OldStatus} → {NewStatus}",
    nameof({Entity}), entity.Id, oldStatus, newStatus);
```

### Outbox/Inbox Processing

```csharp
// Successful processing
logger.LogDebug("Processed outbox message {MessageId}", message.Id);

// Failed processing (retryable)
logger.LogWarning(
    "Failed to process outbox message {MessageId}, attempt {RetryCount}: {Error}",
    message.Id, message.RetryCount, exception.Message);

// Failed processing (permanent)
logger.LogError(exception,
    "Permanently failed to process outbox message {MessageId} after {RetryCount} attempts",
    message.Id, message.RetryCount);
```

---

## What to Log

**Always log:**
- Integration event processing (event type + entity identity)
- Entity state transitions (status changes, lifecycle advances)
- External service calls (request/response summary)
- Cache removal events (data loss)
- Retry attempts and failures

**Never log:**
- `[SensitiveData]` fields (addresses, phone, email, financial amounts)
- Full request/response bodies (use correlation IDs instead)
- Passwords, tokens, API keys, connection strings
- PII in any form

**Use entity Id in logs:**
```csharp
// CORRECT
logger.LogInformation("{Entity} {EntityId} updated", nameof({Entity}), entity.Id);

// WRONG — logs the whole object, may include PII
logger.LogInformation("Entity updated: {Entity}", entity);
```

---

## Injecting ILogger

```csharp
// Primary constructor injection (preferred)
internal sealed class {EventName}IntegrationEventHandler(
    ICacheWriteScope cacheWriteScope,
    I{SourceEntity}CacheWriter cacheWriter,
    IDateTimeProvider dateTimeProvider,
    ILogger<{EventName}IntegrationEventHandler> logger)
    : IntegrationEventHandler<{EventName}IntegrationEvent>
```

The `ILogger<T>` generic parameter must always match the containing class for proper log categorization.

---

## Checklist

- [ ] Structured placeholders (not string interpolation or concatenation)
- [ ] Correct log level (Info for normal, Warning for recoverable issues, Error for failures)
- [ ] Integration event handlers log event type + entity Id on entry
- [ ] Domain event handlers that publish integration events log entry (event type + entity Id) and publish confirmation (integration event name + entity Id)
- [ ] Remove/delete events logged at Warning level
- [ ] No `[SensitiveData]` fields in log messages
- [ ] Entity Id used in logs (not whole entity object)
- [ ] `ILogger<T>` generic matches containing class
