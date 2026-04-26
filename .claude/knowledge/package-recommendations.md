# Package Recommendations

> Vetted packages used in this template. Every entry includes rationale and when NOT to use it.

## Critical: Always Use Latest Stable Versions

Never rely on version numbers in this file or from memory — they go stale. When adding a package:

1. **Preferred:** `dotnet add package <name>` with no `--version` — NuGet resolves latest stable automatically
2. **Microsoft packages:** Always match the .NET version (e.g., `10.x` for .NET 10)
3. **Third-party:** Latest stable targeting .NET 10 or `netstandard2.0+`

---

## In-Process Messaging / Mediator

### MediatR ✅ (What this template uses)

- **Package:** `MediatR` (12.x — MIT license)
- **Rationale:** v12 is MIT-licensed and the version this template is built on. Provides `IRequest<T>`, `IRequestHandler<T,R>`, `IPipelineBehavior<T,R>`, and `INotificationHandler<T>`. Well understood by Claude and the .NET community.
- **Important:** v13+ introduced a commercial license. Stay on v12.x unless you purchase a license.
- **When NOT to use:** Never replace with v13+ without verifying licensing with your organization.

### Mediator (Source-Generated Alternative)

- **Package:** `Mediator.Abstractions` + `Mediator.SourceGenerator`
- **License:** MIT
- **Rationale:** Source-generated, AOT-compatible, near-identical API to MediatR. Faster at runtime. If starting fresh this is worth considering, but migrating from MediatR v12 has no compelling reason unless you need AOT.
- **When NOT to use:** If the team is familiar with MediatR and v12 meets all needs — the migration cost is not justified.

---

## Validation

### FluentValidation ✅

- **Package:** `FluentValidation` (12.x), `FluentValidation.DependencyInjectionExtensions`
- **Rationale:** Expressive validation rules in a separate class per command. Integrates with MediatR pipeline behaviors. Supports async validation for DB-dependent rules. Keeps validation out of handlers and entities.
- **When NOT to use:** For trivial single-field validation where a guard clause in the entity is cleaner.

---

## ORM / Data Access

### Entity Framework Core + Npgsql ✅

- **Packages:** `Microsoft.EntityFrameworkCore`, `Npgsql.EntityFrameworkCore.PostgreSQL`, `Microsoft.EntityFrameworkCore.Design`, `EFCore.NamingConventions`
- **Rationale:** Primary ORM for all write operations, relationship loading, and migrations. `EFCore.NamingConventions` enforces `snake_case` column naming automatically. `Microsoft.EntityFrameworkCore.Design` required for EF tooling.
- **When NOT to use:** Complex reporting queries with CTEs, window functions, or aggregates — use Dapper instead (see below).

### Dapper ✅

- **Package:** `Dapper`, `Npgsql` (for raw connection)
- **Rationale:** Used alongside EF Core for complex read queries — reports, dashboards, cross-module projections. Provides direct SQL control without LINQ translation limitations.
- **When NOT to use:** For simple CRUD — EF Core handles this better. Never use Dapper for writes; keep all mutations through EF Core's change tracker.

**Rule: EF Core for writes and simple reads. Dapper for complex read queries.**

---

## Background Jobs

### Quartz.NET ✅

- **Packages:** `Quartz`, `Quartz.Extensions.Hosting`
- **Rationale:** Persistent job scheduling for the outbox processor, inbox processor, and any scheduled background tasks. Integrates with .NET hosted services. PostgreSQL job store keeps jobs durable across restarts.
- **When NOT to use:** For a one-time fire-and-forget task — use `IHostedService` directly. For event-driven work — use the SQS consumer pattern instead.

---

## Caching

### StackExchange.Redis via ICacheService ✅

- **Package:** `Microsoft.Extensions.Caching.StackExchangeRedis`
- **Rationale:** Backs the `ICacheService` abstraction (`src/Common/Application/Caching/ICacheService.cs`). Redis provides distributed caching shared across all service instances.
- **When NOT to use:** If you only need single-instance in-process caching — use `IMemoryCache` directly and skip Redis.

> **Note on HybridCache:** .NET 10 ships `HybridCache` (L1+L2 with stampede protection). This template uses `ICacheService` wrapping `IDistributedCache` instead — a deliberate choice to keep the caching abstraction testable and simple. Do not swap to `HybridCache` without updating the abstraction layer throughout.

---

## Resilience

### Microsoft.Extensions.Http.Resilience ✅

- **Packages:** `Microsoft.Extensions.Http.Resilience`, `Microsoft.Extensions.Resilience`
- **Rationale:** Wraps Polly v8 with a .NET-native API. `AddStandardResilienceHandler()` provides retry, circuit breaker, and timeout on HTTP clients. `ResiliencePipelineBuilder` used directly for non-HTTP calls (see `ResilientEventBusWrapper`).
- **When NOT to use:** For internal in-process calls — resilience overhead is unnecessary.

---

## Authentication

### JWT Bearer ✅

- **Package:** `Microsoft.AspNetCore.Authentication.JwtBearer`
- **Rationale:** Standard JWT validation for ASP.NET Core. Works with any OIDC-compliant provider (Azure AD, Auth0, Okta). Configuration in `AuthenticationOptions` section of appsettings.

### Azure.Identity ✅

- **Package:** `Azure.Identity`
- **Rationale:** Used to access Azure Key Vault and other Azure resources with managed identity or service principal credentials. Required when running in Azure environments.
- **When NOT to use:** If running exclusively on AWS — use AWS Secrets Manager via `AWSSDK.SecretsManager` instead (already included).

---

## AWS Integration

### AWS SDK ✅

- **Packages:** `AWSSDK.EventBridge`, `AWSSDK.SQS`, `AWSSDK.SecretsManager`, `AWSSDK.SimpleSystemsManagement`, `AWSSDK.Extensions.NETCore.Setup`
- **Rationale:** This template is designed for AWS deployment. EventBridge is the integration event bus. SQS backs the outbox/inbox queues. Secrets Manager stores sensitive config. SSM Parameter Store stores non-sensitive config.
- **When NOT to use:** If deploying to Azure instead — replace with Azure Service Bus, Azure Key Vault, and Azure App Configuration equivalents.

---

## API Versioning

### Asp.Versioning ✅

- **Packages:** `Asp.Versioning.Http`, `Asp.Versioning.Mvc.ApiExplorer`
- **Rationale:** URL segment versioning (`/api/v1/...`). All endpoints declare `.MapToApiVersion(new ApiVersion(1, 0))`. Required by every endpoint in this template.
- **When NOT to use:** Never remove — all existing endpoints are versioned. Adding an unversioned endpoint breaks the convention.

---

## API Documentation

### Swashbuckle + Microsoft.AspNetCore.OpenApi ✅

- **Packages:** `Swashbuckle.AspNetCore`, `Microsoft.AspNetCore.OpenApi`, `Microsoft.OpenApi`
- **Rationale:** Template currently uses both for OpenAPI spec generation and Swagger UI. `Microsoft.AspNetCore.OpenApi` is the built-in .NET 10 spec generator; `Swashbuckle` provides the UI.
- **Future:** Consider migrating to Scalar UI (drop Swashbuckle, keep `Microsoft.AspNetCore.OpenApi`) for a better developer experience.

---

## Health Checks

### AspNetCore.HealthChecks ✅

- **Packages:** `AspNetCore.HealthChecks.NpgSql`, `AspNetCore.HealthChecks.Redis`, `AspNetCore.HealthChecks.UI.Client`
- **Rationale:** Liveness and readiness probes for PostgreSQL and Redis. Required for ECS health checks and load balancer registration.
- **When NOT to use:** Never remove — ECS task health depends on these.

---

## Logging

### Serilog ✅

- **Packages:** `Serilog.AspNetCore`, `Serilog.Enrichers.CorrelationId`, `Serilog.Sinks.Console`
- **Rationale:** Structured logging with correlation ID enrichment. Console sink outputs JSON for CloudWatch log ingestion. Add additional sinks (Seq, file) for local development.
- **When NOT to use:** Never replace with `Microsoft.Extensions.Logging` alone — structured log properties and correlation IDs require Serilog.

---

## Testing

### xUnit ✅

- **Packages:** `xunit`, `xunit.runner.visualstudio`, `Microsoft.NET.Test.Sdk`
- **Rationale:** Standard .NET test framework. All tests in this template use xUnit `[Fact]` and `[Theory]`.

### NSubstitute ✅

- **Package:** `NSubstitute`
- **Rationale:** Mocking library for application layer unit tests. Used to mock `IRepository`, `IUnitOfWork`, and other interfaces in handler tests.
- **When NOT to use:** Integration tests — use real implementations with Respawn.

### Bogus ✅

- **Package:** `Bogus`
- **Rationale:** Fake data generation for test factories. Generates realistic names, emails, addresses, and domain-specific values.

### Respawn ✅

- **Package:** `Respawn`
- **Rationale:** Resets the test database to a clean state between integration tests by deleting rows in dependency order. Faster than dropping and recreating the database.
- **When NOT to use:** Unit tests — no database involved.

### Microsoft.AspNetCore.Mvc.Testing ✅

- **Package:** `Microsoft.AspNetCore.Mvc.Testing`
- **Rationale:** `WebApplicationFactory<T>` for in-process integration testing of the full HTTP pipeline.

> **Note on Testcontainers:** This template does not use Testcontainers. Integration tests connect to a pre-existing test database (configured via environment variables) and reset state with Respawn. If you prefer Docker-based database isolation, `Testcontainers.PostgreSql` is compatible but requires Docker in CI.

---

## JSON

### Newtonsoft.Json

- **Package:** `Newtonsoft.Json`
- **Rationale:** Used specifically for JSONB serialization in `VersionedJsonConverter<T>` for EF Core. `System.Text.Json` is used everywhere else.
- **When NOT to use:** Do not use Newtonsoft.Json in new code. It is retained only for the JSONB versioning pattern. All other serialization uses `System.Text.Json`.

---

## Packages NOT in This Template (and Why)

| Package | Reason Not Used |
|---------|----------------|
| `MassTransit` | Commercial license from v9. AWS SDK handles our event bus directly. |
| `Wolverine` | Would require replacing MediatR + Quartz. Not worth the migration. |
| `HybridCache` | Template uses `ICacheService`/`IDistributedCache` abstraction instead. |
| `Mediator` (source-gen) | MediatR v12 (MIT) already in place with no migration benefit. |
| `Testcontainers` | Template uses Respawn + pre-existing test DB. Docker not required in CI. |
| `AutoMapper` | Explicit mapping in handlers/endpoints is preferred — mappings are visible. |
| `Refit` | Typed HTTP clients hand-written for clarity. Add if external HTTP surface grows large. |
| `Scrutor` | DI decorators registered manually (e.g., `ResilientEventBusWrapper`). Add if decorator count grows. |
