---
name: httpclient-factory
description: Use when adding outbound HTTP calls to external services — covers IHttpClientFactory, typed clients, DelegatingHandlers, and resilience integration
---

# HttpClient Factory

## Concept

Never construct `HttpClient` directly — it causes socket exhaustion and DNS staleness. Use `IHttpClientFactory` through named or typed clients registered in the module's Infrastructure layer. Pair every external HTTP client with `AddStandardResilienceHandler()` for automatic retry, circuit breaking, and timeout.

---

## Typed Client Pattern (Recommended)

Define a strongly-typed client in the module's Infrastructure layer. External service clients belong in `src/Modules/{Module}/Infrastructure/ExternalServices/`.

**Interface** (`src/Modules/{Module}/Application/ExternalServices/I{Service}Client.cs`):
```csharp
public interface I{Service}Client
{
    Task<Result<{Response}>> Get{Resource}Async(string id, CancellationToken ct = default);
    Task<Result> Post{Action}Async({Request} request, CancellationToken ct = default);
}
```

**Implementation** (`src/Modules/{Module}/Infrastructure/ExternalServices/{Service}Client.cs`):
```csharp
internal sealed class {Service}Client(
    HttpClient httpClient,
    ILogger<{Service}Client> logger) : I{Service}Client
{
    public async Task<Result<{Response}>> Get{Resource}Async(string id, CancellationToken ct = default)
    {
        var response = await httpClient.GetAsync($"/api/resource/{id}", ct);

        if (!response.IsSuccessStatusCode)
        {
            logger.LogWarning(
                "{Service} returned {StatusCode} for resource {Id}",
                nameof({Service}Client), response.StatusCode, id);

            return response.StatusCode == System.Net.HttpStatusCode.NotFound
                ? Result.Failure<{Response}>({Entity}Errors.NotFound(id))
                : Result.Failure<{Response}>({Entity}Errors.ExternalServiceFailure);
        }

        var result = await response.Content.ReadFromJsonAsync<{Response}>(ct);
        return result!;
    }
}
```

**Registration** (in module Infrastructure Startup):
```csharp
internal static IServiceCollection Add{Module}Infrastructure(
    this IServiceCollection services,
    IConfiguration configuration)
{
    services.AddHttpClient<I{Service}Client, {Service}Client>(client =>
    {
        client.BaseAddress = new Uri(configuration["{Service}:BaseUrl"]!);
        client.DefaultRequestHeaders.Add("Accept", "application/json");
    })
    .AddStandardResilienceHandler();  // retry + circuit breaker + timeout

    return services;
}
```

---

## DelegatingHandler — Cross-Cutting Concerns

Use `DelegatingHandler` for authentication headers, correlation IDs, and request logging. Never set `DefaultRequestHeaders` on the shared client instance.

**Auth Header Handler:**
```csharp
internal sealed class BearerTokenHandler(ITokenProvider tokenProvider) : DelegatingHandler
{
    protected override async Task<HttpResponseMessage> SendAsync(
        HttpRequestMessage request,
        CancellationToken cancellationToken)
    {
        var token = await tokenProvider.GetTokenAsync(cancellationToken);
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);
        return await base.SendAsync(request, cancellationToken);
    }
}
```

**Correlation ID Handler:**
```csharp
internal sealed class CorrelationIdHandler(IHttpContextAccessor httpContextAccessor) : DelegatingHandler
{
    protected override async Task<HttpResponseMessage> SendAsync(
        HttpRequestMessage request,
        CancellationToken cancellationToken)
    {
        var correlationId = httpContextAccessor.HttpContext?.TraceIdentifier ?? Guid.CreateVersion7().ToString();
        request.Headers.TryAddWithoutValidation("X-Correlation-Id", correlationId);
        return await base.SendAsync(request, cancellationToken);
    }
}
```

**Registering handlers:**
```csharp
services.AddTransient<BearerTokenHandler>();
services.AddTransient<CorrelationIdHandler>();

services.AddHttpClient<I{Service}Client, {Service}Client>(client =>
{
    client.BaseAddress = new Uri(configuration["{Service}:BaseUrl"]!);
})
.AddHttpMessageHandler<CorrelationIdHandler>()
.AddHttpMessageHandler<BearerTokenHandler>()
.AddStandardResilienceHandler();
```

---

## Configuration

```json
{
  "{Service}": {
    "BaseUrl": "https://api.external-service.com"
  }
}
```

Bind to a typed options class using the Options pattern — never read `IConfiguration` directly inside the client.

---

## Error Handling in Clients

Map HTTP status codes to domain errors. Clients return `Result<T>` — never throw for expected failures.

```csharp
return response.StatusCode switch
{
    System.Net.HttpStatusCode.NotFound    => Result.Failure<{T}>({Entity}Errors.NotFound(id)),
    System.Net.HttpStatusCode.Conflict    => Result.Failure<{T}>({Entity}Errors.AlreadyExists),
    System.Net.HttpStatusCode.Unauthorized => Result.Failure<{T}>({Entity}Errors.Unauthorized),
    _ when !response.IsSuccessStatusCode  => Result.Failure<{T}>({Entity}Errors.ExternalServiceFailure),
    _                                      => Result.Success(await response.Content.ReadFromJsonAsync<{T}>(ct)!)
};
```

---

## Rules

1. **Never `new HttpClient()`** — always `IHttpClientFactory` via typed or named clients
2. **Typed client over named** — typed clients give compile-time safety and clear ownership
3. **`AddStandardResilienceHandler()` on every external client** — never call external services without resilience
4. **DelegatingHandlers for cross-cutting concerns** — auth, correlation ID, logging; not inline in the client
5. **Return `Result<T>` from clients** — map HTTP errors to domain errors; don't throw
6. **Never set `DefaultRequestHeaders` on shared instances** — use `DelegatingHandler` for per-request headers
7. **Register in module Infrastructure** — HTTP clients are an infrastructure concern

---

## Checklist

- [ ] Client interface in `Application/ExternalServices/`
- [ ] Implementation in `Infrastructure/ExternalServices/`
- [ ] `AddHttpClient<I{Client}, {Client}>()` with `BaseAddress` set from config
- [ ] `AddStandardResilienceHandler()` chained
- [ ] Auth and correlation ID via `DelegatingHandler`, not inline code
- [ ] Client returns `Result<T>` — maps HTTP status codes to domain errors
- [ ] No `new HttpClient()` anywhere
