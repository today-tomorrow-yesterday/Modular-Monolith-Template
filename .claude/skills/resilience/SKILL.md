---
name: resilience
description: Use when adding resilience (retry, circuit breaker, timeout) to external service calls — covers Polly v8 ResiliencePipelineBuilder and the decorator pattern used in this template
---

# Resilience Patterns

## Concept

The template uses Polly v8 via the decorator pattern. External service calls (EventBridge, third-party APIs) are wrapped in a resilience decorator that adds timeout → retry → circuit breaker → per-attempt timeout. The `ResilientEventBusWrapper` is the canonical example.

## Sample Module Reference

| Pattern | File |
|---------|------|
| Resilience decorator | `src/Common/Infrastructure/Resilience/ResilientEventBusWrapper.cs` |
| Resilience options | `src/Common/Infrastructure/Resilience/ResilienceOptions.cs` |

---

## Pipeline Order

Always stack strategies outermost to innermost:

```
1. Total timeout      — caps the entire operation including all retries
2. Retry              — retries failed attempts with exponential backoff
3. Circuit breaker    — fails fast when error threshold exceeded
4. Per-attempt timeout — caps each individual attempt
```

```csharp
_resiliencePipeline = new ResiliencePipelineBuilder()
    .AddTimeout(totalTimeoutOptions)
    .AddRetry(retryOptions)
    .AddCircuitBreaker(circuitBreakerOptions)
    .AddTimeout(attemptTimeoutOptions)   // innermost — per attempt
    .Build();
```

---

## Decorator Pattern Template

Wrap any `IService` with a resilient version by implementing the same interface and decorating the inner service.

**File:** `src/Common/Infrastructure/Resilience/Resilient{Service}Wrapper.cs`

```csharp
internal sealed class Resilient{Service}Wrapper : I{Service}
{
    private readonly I{Service} _inner;
    private readonly ResiliencePipeline _pipeline;
    private readonly ILogger<Resilient{Service}Wrapper> _logger;

    public Resilient{Service}Wrapper(
        I{Service} inner,
        IOptions<ResilienceOptions> options,
        ILogger<Resilient{Service}Wrapper> logger)
    {
        _inner = inner;
        _logger = logger;

        var o = options.Value;

        _pipeline = new ResiliencePipelineBuilder()
            .AddTimeout(new TimeoutStrategyOptions
            {
                Timeout = TimeSpan.FromSeconds(o.Timeout.TotalTimeoutSeconds),
                OnTimeout = args =>
                {
                    _logger.LogError("Total timeout exceeded after {Seconds}s", o.Timeout.TotalTimeoutSeconds);
                    return ValueTask.CompletedTask;
                }
            })
            .AddRetry(new RetryStrategyOptions
            {
                MaxRetryAttempts = o.Retry.MaxRetryAttempts,
                Delay = TimeSpan.FromMilliseconds(o.Retry.BaseDelayMilliseconds),
                BackoffType = DelayBackoffType.Exponential,
                UseJitter = o.Retry.UseJitter,
                OnRetry = args =>
                {
                    _logger.LogWarning(
                        "Retry {Attempt}/{Max} after {Delay}ms. Exception: {Message}",
                        args.AttemptNumber,
                        o.Retry.MaxRetryAttempts,
                        args.RetryDelay.TotalMilliseconds,
                        args.Outcome.Exception?.Message ?? "none");
                    return ValueTask.CompletedTask;
                }
            })
            .AddCircuitBreaker(new CircuitBreakerStrategyOptions
            {
                SamplingDuration = TimeSpan.FromSeconds(o.CircuitBreaker.SamplingDurationSeconds),
                FailureRatio = o.CircuitBreaker.FailureRatio,
                MinimumThroughput = o.CircuitBreaker.MinimumThroughput,
                BreakDuration = TimeSpan.FromSeconds(o.CircuitBreaker.BreakDurationSeconds),
                OnOpened = args =>
                {
                    _logger.LogError("Circuit breaker OPENED. Exception: {Message}", args.Outcome.Exception?.Message);
                    return ValueTask.CompletedTask;
                },
                OnClosed = _ =>
                {
                    _logger.LogInformation("Circuit breaker CLOSED. Resuming normal operations.");
                    return ValueTask.CompletedTask;
                }
            })
            .AddTimeout(new TimeoutStrategyOptions
            {
                Timeout = TimeSpan.FromSeconds(o.Timeout.AttemptTimeoutSeconds)
            })
            .Build();
    }

    public async Task DoWorkAsync(/* params */, CancellationToken cancellationToken = default)
    {
        await _pipeline.ExecuteAsync(
            async ct => await _inner.DoWorkAsync(/* params */, ct),
            cancellationToken);
    }
}
```

---

## Registering the Decorator

Register the real implementation first, then decorate it.

```csharp
// In module Infrastructure Startup or InfrastructureConfiguration.cs
services.AddScoped<I{Service}, {Service}>();  // real implementation
services.Decorate<I{Service}, Resilient{Service}Wrapper>();  // Scrutor decorator
```

Or manually:

```csharp
services.AddScoped<I{Service}>(sp =>
{
    var inner = sp.GetRequiredService<{Service}>();
    var options = sp.GetRequiredService<IOptions<ResilienceOptions>>();
    var logger = sp.GetRequiredService<ILogger<Resilient{Service}Wrapper>>();
    return new Resilient{Service}Wrapper(inner, options, logger);
});
```

---

## ResilienceOptions Configuration

```json
{
  "Resilience": {
    "Retry": {
      "MaxRetryAttempts": 3,
      "BaseDelayMilliseconds": 500,
      "UseJitter": true
    },
    "CircuitBreaker": {
      "SamplingDurationSeconds": 30,
      "FailureRatio": 0.5,
      "MinimumThroughput": 5,
      "BreakDurationSeconds": 15
    },
    "Timeout": {
      "TotalTimeoutSeconds": 30,
      "AttemptTimeoutSeconds": 8
    }
  }
}
```

---

## HTTP Client Resilience

For outbound HTTP calls, use `AddStandardResilienceHandler()` — it wires retry, circuit breaker, and timeout automatically.

```csharp
// In module Infrastructure Startup
services.AddHttpClient<IPaymentClient, PaymentClient>(client =>
{
    client.BaseAddress = new Uri(configuration["Payment:BaseUrl"]!);
})
.AddStandardResilienceHandler();  // retry + circuit breaker + timeout out of the box
```

---

## When NOT to Retry

Never retry non-idempotent operations without idempotency guarantees. Add idempotency keys or use `ShouldHandle` to restrict retry to specific exceptions.

```csharp
new RetryStrategyOptions
{
    ShouldHandle = new PredicateBuilder()
        .Handle<TimeoutRejectedException>()
        .Handle<HttpRequestException>(),
    // ... other options
}
```

---

## Rules

1. **Decorator pattern** — never add retry logic inside the service itself; wrap it externally
2. **Pipeline order** — total timeout → retry → circuit breaker → attempt timeout (outermost first)
3. **Log on retry and circuit state changes** — always log with structured context
4. **Config-driven** — all durations and thresholds via `ResilienceOptions` (never hardcoded)
5. **HTTP clients** — use `AddStandardResilienceHandler()` instead of manual pipeline
6. **Don't retry non-idempotent writes** — use `ShouldHandle` to restrict retryable exceptions

---

## Checklist

- [ ] Decorator implements the same interface as the wrapped service
- [ ] Pipeline order: total timeout → retry → circuit breaker → attempt timeout
- [ ] All thresholds/delays loaded from `IOptions<ResilienceOptions>` (not hardcoded)
- [ ] `OnRetry`, `OnOpened`, `OnClosed` log structured messages with context
- [ ] Decorator registered after the inner service (Scrutor `.Decorate<>()` or manual factory)
- [ ] HTTP clients use `AddStandardResilienceHandler()` not manual pipeline
