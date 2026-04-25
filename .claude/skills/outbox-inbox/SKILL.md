---
name: outbox-inbox
description: Use when adding outbox/inbox background jobs to a new module - covers the three Quartz jobs (ProcessOutboxJob, ProcessInboxJob, ProcessSqsJob), module registration, and configuration
---

# Outbox / Inbox Pattern

## Concept

The transactional outbox guarantees domain events are never lost. When a domain entity raises a domain event and EF Core saves changes, an `InsertOutboxMessagesInterceptor` writes the serialized events to `messaging.outbox_messages` in the same database transaction. A Quartz background job (`ProcessOutboxJob`) polls this table and fires the domain event handlers. This decouples persistence from handler execution and survives process crashes.

The inbox mirrors this for incoming integration events: EventBridge routes events to an SQS queue, `ProcessSqsJob` polls SQS and writes to `messaging.inbox_messages`, then `ProcessInboxJob` fires the registered `IntegrationEventHandler<T>` classes. Idempotency is enforced via `*_message_consumers` tables — each handler records its consumption, and duplicates are silently skipped.

**You never touch the outbox/inbox tables directly.** You only need to:
1. Create the three job classes (thin wrappers over the base classes)
2. Register them in your module's DI
3. Add configuration to `appsettings.json`

## Sample Module Reference

> SampleOrders has all three jobs fully implemented. Read these as the canonical reference.

| Job | File |
|-----|------|
| ProcessOutboxJob | `src/Modules/SampleOrders/Infrastructure/Outbox/ProcessOutboxJob.cs` |
| ProcessInboxJob | `src/Modules/SampleOrders/Infrastructure/Inbox/ProcessInboxJob.cs` |
| ProcessSqsJob | `src/Modules/SampleOrders/Infrastructure/EventBus/ProcessSqsJob.cs` |
| Module registration | `src/Modules/SampleOrders/Infrastructure/SampleOrdersModule.cs` |
| Outbox message entity | `src/Common/Infrastructure/Outbox/Persistence/OutboxMessage.cs` |
| EF interceptor (auto-wired) | `src/Common/Infrastructure/Outbox/Persistence/InsertOutboxMessagesInterceptor.cs` |

---

## How It Works

```
Domain entity raises event via Raise()
    ↓
EF SaveChanges() → InsertOutboxMessagesInterceptor
    ↓ (same transaction)
messaging.outbox_messages (serialized domain event)
    ↓
ProcessOutboxJob (Quartz, runs every N seconds)
    ↓
Domain event handlers fire (e.g., OrderPlacedDomainEventHandler)
    ↓
Handler publishes integration event via IEventBus.PublishAsync()
    ↓
AWS EventBridge → SQS queue
    ↓
ProcessSqsJob (Quartz, polls SQS)
    ↓
messaging.inbox_messages
    ↓
ProcessInboxJob (Quartz, runs every N seconds)
    ↓
Integration event handlers fire (e.g., ProductCreatedIntegrationEventHandler)
```

---

## Templates

### 1. ProcessOutboxJob

**File:** `src/Modules/{Module}/Infrastructure/Outbox/ProcessOutboxJob.cs`

```csharp
using System.Reflection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using ModularTemplate.Application.Abstractions.Clock;
using ModularTemplate.Infrastructure.Outbox.Job;
using ModularTemplate.Infrastructure.Persistence;
using Modules.{Module}.Application;
using Modules.{Module}.Infrastructure.Persistence;
using Quartz;

namespace Modules.{Module}.Infrastructure.Outbox;

[DisallowConcurrentExecution]
internal sealed class ProcessOutboxJob(
    IDbConnectionFactory<I{Module}Module> dbConnectionFactory,
    IServiceScopeFactory serviceScopeFactory,
    IDateTimeProvider dateTimeProvider,
    IOptions<OutboxOptions> outboxOptions,
    IFeatureFlagService featureFlagService,
    ILogger<ProcessOutboxJob> logger)
    : ProcessOutboxJobBase<I{Module}Module>(
        dbConnectionFactory,
        serviceScopeFactory,
        dateTimeProvider,
        outboxOptions,
        featureFlagService,
        logger)
{
    protected override string ModuleName => "{Module}";
    protected override string Schema => Schemas.{Module};
    protected override Assembly HandlersAssembly => Application.AssemblyReference.Assembly;
}
```

---

### 2. ProcessInboxJob

**File:** `src/Modules/{Module}/Infrastructure/Inbox/ProcessInboxJob.cs`

```csharp
using System.Reflection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using ModularTemplate.Application.Abstractions.Clock;
using ModularTemplate.Infrastructure.Inbox.Job;
using ModularTemplate.Infrastructure.Persistence;
using Modules.{Module}.Application;
using Modules.{Module}.Infrastructure.Persistence;
using Quartz;

namespace Modules.{Module}.Infrastructure.Inbox;

[DisallowConcurrentExecution]
internal sealed class ProcessInboxJob(
    IDbConnectionFactory<I{Module}Module> dbConnectionFactory,
    IServiceScopeFactory serviceScopeFactory,
    IDateTimeProvider dateTimeProvider,
    IOptions<InboxOptions> inboxOptions,
    IFeatureFlagService featureFlagService,
    ILogger<ProcessInboxJob> logger)
    : ProcessInboxJobBase<I{Module}Module>(
        dbConnectionFactory,
        serviceScopeFactory,
        dateTimeProvider,
        inboxOptions,
        featureFlagService,
        logger)
{
    protected override string ModuleName => "{Module}";
    protected override string Schema => Schemas.{Module};
    protected override Assembly HandlersAssembly => Presentation.AssemblyReference.Assembly;
}
```

---

### 3. ProcessSqsJob

**File:** `src/Modules/{Module}/Infrastructure/EventBus/ProcessSqsJob.cs`

```csharp
using Amazon.SQS;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using ModularTemplate.Infrastructure.EventBus.Aws;
using Quartz;

namespace Modules.{Module}.Infrastructure.EventBus;

[DisallowConcurrentExecution]
internal sealed class ProcessSqsJob(
    IAmazonSQS sqsClient,
    IEventDispatcher eventDispatcher,
    IOptions<SqsConsumerOptions> options,
    IFeatureFlagService featureFlagService,
    ILogger<ProcessSqsJob> logger)
    : SqsPollingJobBase(sqsClient, eventDispatcher, options, featureFlagService, logger)
{
    protected override string ModuleName => "{Module}";
}
```

---

### 4. Module Registration

**In** `src/Modules/{Module}/Infrastructure/{Module}Module.cs`:

```csharp
// SQS polling — use the convenience extension (wraps options binding + Quartz registration)
services.AddSqsPolling<ProcessSqsJob>(environment);

// Outbox
services.AddOptions<OutboxOptions>()
    .Bind(configuration.GetSection("Messaging:Outbox"))
    .ValidateDataAnnotations()
    .ValidateOnStart();
services.ConfigureOptions<ConfigureProcessOutboxJob<ProcessOutboxJob>>();

// Inbox
services.AddOptions<InboxOptions>()
    .Bind(configuration.GetSection("Messaging:Inbox"))
    .ValidateDataAnnotations()
    .ValidateOnStart();
services.ConfigureOptions<ConfigureProcessInboxJob<ProcessInboxJob>>();
```

> **Note:** `AddSqsPolling<TJob>(environment)` is a common infrastructure extension that handles `SqsConsumerOptions` binding and `ConfigureProcessSqsJob<TJob>` registration in one call. Use it instead of the three manual lines. Check `src/Common/Infrastructure/EventBus/` for the definition if you need to verify what it does.

---

### 5. Configuration (`appsettings.json`)

```json
"Messaging": {
  "Outbox": {
    "IntervalInSeconds": 10,
    "BatchSize": 20,
    "MaxRetries": 3
  },
  "Inbox": {
    "IntervalInSeconds": 10,
    "BatchSize": 20,
    "MaxRetries": 3
  },
  "SqsConsumer": {
    "QueueUrl": "https://sqs.{region}.amazonaws.com/{account}/{module}-queue",
    "MaxMessages": 10,
    "WaitTimeSeconds": 20
  }
}
```

---

## Key Rules

- `[DisallowConcurrentExecution]` on all three job classes — prevents overlapping Quartz runs
- `ModuleName` must match the module name string exactly — used in log messages and metrics
- `Schema` in both `ProcessOutboxJob` and `ProcessInboxJob` is the module's domain schema (e.g., `Schemas.Orders`) — declared abstract in both base classes, must be implemented in both
- `HandlersAssembly` in `ProcessOutboxJob` points to `Application.AssemblyReference.Assembly` — where domain event handlers live
- `HandlersAssembly` in `ProcessInboxJob` points to `Presentation.AssemblyReference.Assembly` — where integration event handlers live
- Idempotency is automatic — handled by `IdempotentDomainEventHandlerBase` and `IdempotentIntegrationEventHandlerBase`
- The `messaging` schema tables (`outbox_messages`, `inbox_messages`, `outbox_message_consumers`, `inbox_message_consumers`) are created by shared migrations — do not redefine them per module

---

## Checklist

- [ ] `ProcessOutboxJob` extends `ProcessOutboxJobBase<I{Module}Module>`
- [ ] `ProcessInboxJob` extends `ProcessInboxJobBase<I{Module}Module>`
- [ ] `ProcessSqsJob` extends `SqsPollingJobBase`
- [ ] All three jobs have `[DisallowConcurrentExecution]` and are `internal sealed`
- [ ] `ModuleName` property set to module name string
- [ ] `Schema` set to the module's primary schema constant — required in BOTH `ProcessOutboxJob` and `ProcessInboxJob`
- [ ] `HandlersAssembly` set to `Application.AssemblyReference.Assembly` (outbox) and `Presentation.AssemblyReference.Assembly` (inbox)
- [ ] All three jobs registered via `ConfigureOptions<Configure*Job<TJob>>()`
- [ ] Options bound from `Messaging:Outbox`, `Messaging:Inbox`, `Messaging:SqsConsumer` config sections
- [ ] `appsettings.json` has `Messaging` section with all three sub-sections
