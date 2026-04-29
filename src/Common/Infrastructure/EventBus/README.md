# Event Bus

Cross-module communication via integration events. Publishing goes through AWS EventBridge. Consumption supports two patterns depending on how the queue is wired.

---

## Architecture Overview

```
Publishing Module                         Consuming Module
─────────────────                         ────────────────
Domain Event
    │
    ▼
Outbox Table (same DB transaction)
    │
    ▼
ProcessOutboxJob (Quartz, 10s interval)
    │
    ▼
ResilientEventBusWrapper  ←── IEventBus resolved here
    │  retry · circuit breaker · timeout
    ▼
EmbEventBus
    │  builds EventMessage<T> envelope
    ▼
IEventBridgeProducer.SendEventAsync()
    │
    ▼
AWS EventBridge (HUB/SPOKE)
    │  routing rules match on detail-type
    ▼
SQS Queue  ◄─────────────────────────────── consumer polls ───┐
                                                               │
                                              ┌────────────────┴────────────────┐
                                              │ Option A              Option B   │
                                              │ IEventReceiverFactory SqsJob     │
                                              └────────────────┬────────────────┘
                                                               │
                                                        EventDispatcher
                                                               │
                                                  IIntegrationEventHandler<T>
```

---

## Components

| Component | Location | Purpose |
|-----------|----------|---------|
| `IEventBus` | Application | Publish integration events |
| `IEventDispatcher` | Application | Route incoming event JSON to handlers |
| `IIntegrationEventHandler<T>` | Application | Handle a specific incoming event type |
| `InMemoryEventBus` | `InMemory/` | Development — synchronous, no AWS needed |
| `EmbEventBus` | `Emb/` | Production publisher — wraps `IEventBridgeProducer` |
| `ResilientEventBusWrapper` | `Emb/` | Adds Polly retry/CB/timeout around `EmbEventBus` |
| `IEventReceiverFactory` | `Emb/Consumer/` | **Option A** — creates per-queue `IEventReceiver` instances |
| `EventReceiver` | `Emb/Consumer/` | Polls SQS, routes by `detail-type`, handles large payloads |
| `EmbConsumerWorkerBase` | `Emb/` | Abstract `BackgroundService` — subclasses register handlers |
| `SqsPollingJobBase` | `Aws/` | **Option B** — Quartz job for direct SQS polling |
| `EventDispatcher` | `EventDispatcher.cs` | Resolves event type via `[EventDetailType]` attribute, dispatches to handlers |

---

## Two Consumer Patterns

### Option A — EventBridge consumer (EventBridge-connected queues)

Use this when the SQS queue is wired to AWS EventBridge via a rule. EventBridge wraps your payload in an `EventBridgeMessage<T>` envelope with a `detail-type` field. The `IEventReceiverFactory` handles that envelope format, distributed tracing via `ActivitySource`, and large-payload S3 fallback automatically.

**This is the recommended pattern for inter-module communication via EventBridge.**

```csharp
// Infrastructure/EventBus/MySampleEmbConsumerWorker.cs
internal sealed class MySampleEmbConsumerWorker(
    IEventReceiverFactory receiverFactory,
    IServiceScopeFactory scopeFactory,
    IOptions<EmbConsumerOptions> options,
    ILogger<MySampleEmbConsumerWorker> logger)
    : EmbConsumerWorkerBase(receiverFactory, scopeFactory, options, logger)
{
    protected override void RegisterHandlers(IEventReceiver receiver)
    {
        // The string must match [EventDetailType] on the integration event record
        // AND the EventBridge rule that routes into this module's SQS queue.
        receiver.RegisterEventHandler<JsonElement>("mt.sampleSales.productCreated", Dispatch);
        receiver.RegisterEventHandler<JsonElement>("mt.sampleOrders.orderPlaced", Dispatch);
    }
}
```

```csharp
// In module DI registration (Infrastructure/SampleModule.cs)
services.AddEmbConsumerWorker<MySampleEmbConsumerWorker>(configuration, environment);
services.AddIntegrationEventHandlers(Application.AssemblyReference.Assembly);
```

```json
// appsettings.json
{
  "Messaging": {
    "EmbConsumer": {
      "QueueName": "mt-mysample-queue",
      "MaxMessages": 1,
      "WaitTimeSeconds": 10
    }
  }
}
```

**Required environment variables (non-development):**

| Variable | Example | Notes |
|----------|---------|-------|
| `AWS_ACCOUNT_ID` | `123456789012` | Used to build the SQS queue URL |
| `AWS_REGION` | `us-east-1` | Also accepts `AWS_DEFAULT_REGION` |

---

### Option B — Direct SQS Polling (non-EventBridge queues)

Use this when the SQS queue is NOT connected to EventBridge — for example, a queue populated by a third-party system, a legacy integration, or any queue where you control the message format directly (raw JSON body, not an EventBridge envelope).

```csharp
// Infrastructure/EventBus/ProcessSqsJob.cs
[DisallowConcurrentExecution]
internal sealed class ProcessSqsJob(
    IAmazonSQS sqsClient,
    IEventDispatcher eventDispatcher,
    IOptions<SqsConsumerOptions> options,
    IFeatureFlagService featureFlagService,
    ILogger<ProcessSqsJob> logger)
    : SqsPollingJobBase(sqsClient, eventDispatcher, options, featureFlagService, logger)
{
    protected override string ModuleName => "MyModule";
}
```

```csharp
// In module DI registration — comment out Option A and uncomment Option B
// services.AddEmbConsumerWorker<MySampleEmbConsumerWorker>(configuration, environment);
services.AddSqsPolling<ProcessSqsJob>(environment);
services.AddIntegrationEventHandlers(Application.AssemblyReference.Assembly);
```

```json
// appsettings.json
{
  "Messaging": {
    "SqsConsumer": {
      "SqsQueueUrl": "https://sqs.us-east-1.amazonaws.com/123456789012/my-queue",
      "PollingIntervalSeconds": 5,
      "MaxMessages": 10,
      "VisibilityTimeoutSeconds": 30
    }
  }
}
```

---

## Publishing

Publishing is the same regardless of which consumer pattern the receiving module uses.

```csharp
// In a domain event handler
await _eventBus.PublishAsync(
    new ProductCreatedIntegrationEvent(product.Id, product.Name, product.Price),
    cancellationToken);
```

The resolved `IEventBus` in production is always `ResilientEventBusWrapper → EmbEventBus → IEventBridgeProducer → AWS EventBridge`.

### Marking an Event with Its Detail-Type

Every integration event must carry an `[EventDetailType]` attribute. This string is used as the EventBridge `detail-type` field and is what the consumer uses to route messages to the correct handler.

```csharp
[EventDetailType("mt.sampleSales.productCreated")]
public sealed record ProductCreatedIntegrationEvent(
    Guid ProductId,
    string Name,
    decimal Price) : IIntegrationEvent;
```

The convention is `{costCenter}.{moduleName}.{eventName}` in camelCase.

---

## How `EventDispatcher` Resolves Handlers

`EventDispatcher.DispatchAsync(detailType, jsonBody, ct)` is called by both consumer patterns. It:

1. Tries `Type.GetType(detailType)` — works for assembly-qualified type names
2. Falls back to scanning all loaded assemblies for a type decorated with `[EventDetailType(detailType)]`
3. Deserializes the JSON to that type using Newtonsoft.Json
4. Resolves all `IIntegrationEventHandler<TEvent>` from DI and invokes each

The assembly scan result is cached in a `ConcurrentDictionary` so it only happens once per event type.

---

## Large Payload Handling (Why S3?)

AWS EventBridge has a **256 KB message size limit**. The consumer library handles payloads that exceed this limit by storing the body in S3 and sending only a lightweight pointer through EventBridge:

```json
// What arrives in SQS when the payload is too large
{
  "detail-type": "mt.sample.largeEvent",
  "detail": {
    "data": {
      "LPBucket": "emb-large-payloads-prod",
      "LPKey": "events/2024/01/15/abc123.json"
    }
  }
}
```

`EventMessageDeserializer` detects the `LPBucket`/`LPKey` fields, fetches the real body from S3, and continues deserialization transparently. S3 clients are cached per region by `AmazonS3ClientFactory` to avoid allocating a new connection pool per message.

**For most events this code path never runs.** A typical integration event carrying a few IDs and a name is well under 256 KB. The S3 path exists to be correct in the edge case — it does not add overhead to the normal path.

---

## Implementation Status

| Component | Status | Notes |
|-----------|--------|-------|
| `IEventReceiverFactory` / `EventReceiver` | Production-ready | |
| `EventMessageDeserializer` | Production-ready | |
| `EmbConsumerWorkerBase` | Production-ready | |
| `EventDispatcher` | Production-ready | |
| `EmbEventBus` | Production-ready | |
| `ResilientEventBusWrapper` | Production-ready | |
| `IEventBridgeProducer` / `StubEventBridgeProducer` | **Stub** | Logs and drops — replace with real producer source |
| `SqsPollingJobBase` | Production-ready | |

> **`IEventBridgeProducer` is stubbed.** The `StubEventBridgeProducer` in `Emb/Stubs/EMBProducer.cs` logs a warning and does nothing. Events will not reach EventBridge until this is replaced with the real `ModularTemplate.Infrastructure.EventBus.EventBridge.Producer` source. The consumer side (receiving events) is fully functional.

---

## Module Setup Checklist

When adding EMB consumer support to a new module:

- [ ] Create `Infrastructure/EventBus/{Module}EmbConsumerWorker.cs` extending `EmbConsumerWorkerBase`
- [ ] Register event handlers in `RegisterHandlers()` using the `[EventDetailType]` strings
- [ ] Call `services.AddEmbConsumerWorker<TWorker>(configuration, environment)` in module DI
- [ ] Call `services.AddIntegrationEventHandlers(Application.AssemblyReference.Assembly)`
- [ ] Add `Messaging:EmbConsumer:QueueName` to `appsettings.json`
- [ ] Set `AWS_ACCOUNT_ID` and `AWS_REGION` environment variables in deployment
- [ ] Ensure integration event handlers are idempotent (SQS is at-least-once delivery)

---

## Configuration Reference

### `Messaging:EmbConsumer` (Option A)

| Key | Default | Description |
|-----|---------|-------------|
| `QueueName` | — | **Required.** SQS queue name (not full URL — account/region are read from env vars) |
| `MaxMessages` | `1` | Messages to fetch per poll (1–10) |
| `WaitTimeSeconds` | `10` | SQS long-poll wait time in seconds |

### `Messaging:SqsConsumer` (Option B)

| Key | Default | Description |
|-----|---------|-------------|
| `SqsQueueUrl` | — | **Required.** Full SQS queue URL |
| `PollingIntervalSeconds` | `5` | Quartz trigger interval |
| `MaxMessages` | `10` | Messages to fetch per poll |
| `VisibilityTimeoutSeconds` | `30` | SQS visibility timeout |

### `Messaging:EmbProducer` (publishing)

| Key | Description |
|-----|-------------|
| `EventBus` | EMB event bus name |
| `CostCenter` | Short identifier for cost attribution (e.g. `mt`) |
| `EventSource` | Source string on published events |
| `Reporter` | Reporter identifier |

---

## End-to-End Event Flow (Option A)

```
1. Entity saved + outbox entry written (same DB transaction)
2. ProcessOutboxJob picks up outbox entry (Quartz, every 10s)
3. ResilientEventBusWrapper.PublishAsync() called
4. EmbEventBus builds EventMessage<T> with metadata (traceId, eventType, reporter)
5. IEventBridgeProducer.SendEventAsync() → AWS EventBridge
6. EventBridge rule matches detail-type → routes to SQS queue
7. EmbConsumerWorkerBase polls SQS via IEventReceiver.BeginPollingAsync()
8. EventMessageDeserializer unpacks EventBridgeMessage<T>
   └─ if LPBucket/LPKey present → fetch real body from S3 first
9. EventHandlerRegistration verifies detail-type matches → calls Dispatch()
10. EventDispatcher resolves IIntegrationEventHandler<TEvent> from DI
11. Handler invoked — updates local read model, triggers side effects
12. SQS message deleted
```

---

## Development Environment

No AWS configuration needed. `InMemoryEventBus` is registered automatically when `ASPNETCORE_ENVIRONMENT=Development`.

Both consumer workers (`EmbConsumerWorkerBase`) and Quartz jobs (`SqsPollingJobBase`) are skipped entirely in development — they are only registered in non-development environments.

```csharp
// This is automatic — no action required
if (environment.IsDevelopment())
{
    services.AddScoped<IEventBus, InMemoryEventBus>();
}
```

---

## Related

- [Outbox Pattern](../Outbox/README.md) — Reliable publishing via transactional outbox
- [Inbox Pattern](../Inbox/README.md) — Idempotent message consumption
- [Resilience](../Resilience/README.md) — Retry, circuit breaker, timeout configuration
- [Integration Events — SampleOrders](../../../Modules/SampleOrders/IntegrationEvents/README.md)
- [Integration Events — SampleSales](../../../Modules/SampleSales/IntegrationEvents/README.md)
