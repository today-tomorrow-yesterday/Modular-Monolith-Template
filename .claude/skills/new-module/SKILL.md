---
name: scaffold-new-module
description: Use when creating a new module from scratch - scaffolds directory structure, projects, DbContext, module registration, and wires everything up
---

# Scaffold New Module

## Concept

A new module in this template requires five C# projects (Domain, Application, Infrastructure, IntegrationEvents, Presentation), three background job classes (ProcessOutboxJob, ProcessInboxJob, ProcessSqsJob), a DbContext, and registration in the API host. The structure is rigid by design — every module follows the same layout so you always know where to find things. The sample modules are the canonical reference: delete them when you're ready to build your real domain, but read them first.

## Sample Module Reference

> SampleOrders is the complete reference implementation. Copy its structure, replacing `SampleOrders`/`Orders` with your module name.

| What | File |
|------|------|
| Full module (SampleOrders) | `src/Modules/SampleOrders/` |
| Domain project structure | `src/Modules/SampleOrders/Domain/` |
| Application project structure | `src/Modules/SampleOrders/Application/` |
| Module registration | `src/Modules/SampleOrders/Infrastructure/SampleOrdersModule.cs` |
| DbContext | `src/Modules/SampleOrders/Infrastructure/Persistence/OrdersDbContext.cs` |
| Host registration | `src/Api/Host/Program.cs` |
| Module endpoints wiring | `src/Api/Host/Extensions/ModuleExtensions.cs` |

---

## Inputs

Before starting, confirm:
- **Module name** (e.g., `Billing`) — PascalCase, singular
- **Schema name** (e.g., `billing`) — lowercase, used for DB schema
- **First aggregate** (e.g., `Invoice`) — the initial entity to scaffold

---

## Step 1: Create Project Structure

Create these directories and `.csproj` files under `src/Modules/{Module}/`:

### Domain Project

**File:** `src/Modules/{Module}/Domain/Modules.{Module}.Domain.csproj`
```xml
<Project Sdk="Microsoft.NET.Sdk">
  <ItemGroup>
    <ProjectReference Include="..\..\..\Common\Domain\ModularTemplate.Domain.csproj" />
  </ItemGroup>
</Project>
```

**File:** `src/Modules/{Module}/Domain/I{Module}Module.cs`
```csharp
namespace Modules.{Module}.Domain;

public interface I{Module}Module;
```

### Application Project

**File:** `src/Modules/{Module}/Application/Modules.{Module}.Application.csproj`
```xml
<Project Sdk="Microsoft.NET.Sdk">
  <ItemGroup>
    <PackageReference Include="FluentValidation" Version="12.1.1" />
  </ItemGroup>
  <ItemGroup>
    <ProjectReference Include="..\..\..\Common\Application\ModularTemplate.Application.csproj" />
    <ProjectReference Include="..\Domain\Modules.{Module}.Domain.csproj" />
    <ProjectReference Include="..\IntegrationEvents\Modules.{Module}.IntegrationEvents.csproj" />
  </ItemGroup>
</Project>
```

**File:** `src/Modules/{Module}/Application/AssemblyReference.cs`
```csharp
using System.Reflection;

namespace Modules.{Module}.Application;

public static class AssemblyReference
{
    public static readonly Assembly Assembly = typeof(AssemblyReference).Assembly;
}
```

### IntegrationEvents Project

**File:** `src/Modules/{Module}/IntegrationEvents/Modules.{Module}.IntegrationEvents.csproj`
```xml
<Project Sdk="Microsoft.NET.Sdk">
  <ItemGroup>
    <ProjectReference Include="..\..\..\Common\Application\ModularTemplate.Application.csproj" />
  </ItemGroup>
</Project>
```

### Presentation Project

**File:** `src/Modules/{Module}/Presentation/Modules.{Module}.Presentation.csproj`
```xml
<Project Sdk="Microsoft.NET.Sdk">
  <ItemGroup>
    <ProjectReference Include="..\..\..\Common\Presentation\ModularTemplate.Presentation.csproj" />
    <ProjectReference Include="..\Application\Modules.{Module}.Application.csproj" />
  </ItemGroup>
</Project>
```

**File:** `src/Modules/{Module}/Presentation/AssemblyReference.cs`
```csharp
using System.Reflection;

namespace Modules.{Module}.Presentation;

public static class AssemblyReference
{
    public static readonly Assembly Assembly = typeof(AssemblyReference).Assembly;
}
```

**File:** `src/Modules/{Module}/Presentation/Endpoints/{Module}ModuleEndpoints.cs`
```csharp
using Asp.Versioning.Builder;
using ModularTemplate.Presentation.Endpoints;

namespace Modules.{Module}.Presentation.Endpoints;

public sealed class {Module}ModuleEndpoints : IModuleEndpoints
{
    public void MapEndpoints(WebApplication app, ApiVersionSet apiVersionSet)
    {
        // Register endpoint groups here — see SampleOrders for pattern
    }
}
```

### Infrastructure Project

**File:** `src/Modules/{Module}/Infrastructure/Modules.{Module}.Infrastructure.csproj`
```xml
<Project Sdk="Microsoft.NET.Sdk">
  <ItemGroup>
    <ProjectReference Include="..\..\..\Common\Infrastructure\ModularTemplate.Infrastructure.csproj" />
    <ProjectReference Include="..\Application\Modules.{Module}.Application.csproj" />
    <ProjectReference Include="..\Presentation\Modules.{Module}.Presentation.csproj" />
  </ItemGroup>
</Project>
```

**File:** `src/Modules/{Module}/Infrastructure/Persistence/Schemas.cs`
```csharp
namespace Modules.{Module}.Infrastructure.Persistence;

internal static class Schemas
{
    internal const string {Module} = "{schema}";
}
```

**File:** `src/Modules/{Module}/Infrastructure/Persistence/{Module}DbContext.cs`
```csharp
using Microsoft.EntityFrameworkCore;
using Modules.{Module}.Domain;
using ModularTemplate.Application.Persistence;
using ModularTemplate.Infrastructure.Persistence;

namespace Modules.{Module}.Infrastructure.Persistence;

public sealed class {Module}DbContext(DbContextOptions<{Module}DbContext> options)
    : ModuleDbContext<{Module}DbContext>(options), IUnitOfWork<I{Module}Module>
{
    protected override string Schema => Schemas.{Module};

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        base.OnModelCreating(modelBuilder);
        modelBuilder.ApplyConfigurationsFromAssembly(typeof({Module}DbContext).Assembly);
    }
}
```

**File:** `src/Modules/{Module}/Infrastructure/{Module}Module.cs`
```csharp
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Modules.{Module}.Domain;
using Modules.{Module}.Infrastructure.EventBus;
using Modules.{Module}.Infrastructure.Inbox;
using Modules.{Module}.Infrastructure.Outbox;
using Modules.{Module}.Infrastructure.Persistence;
using ModularTemplate.Application.Persistence;
using ModularTemplate.Infrastructure;
using ModularTemplate.Infrastructure.EventBus;
using ModularTemplate.Infrastructure.Inbox.Job;
using ModularTemplate.Infrastructure.Outbox.Job;
using ModularTemplate.Infrastructure.Persistence;

namespace Modules.{Module}.Infrastructure;

public static class {Module}Module
{
    public static IServiceCollection Add{Module}Module(
        this IServiceCollection services,
        IConfiguration configuration,
        IHostEnvironment environment,
        string databaseConnectionString)
    {
        services
            .AddModuleDataSource<I{Module}Module>(databaseConnectionString)
            .AddPersistence(databaseConnectionString)
            .AddMessaging(configuration, environment);

        return services;
    }

    private static IServiceCollection AddPersistence(
        this IServiceCollection services,
        string databaseConnectionString)
    {
        services.AddModuleDbContext<{Module}DbContext>(databaseConnectionString, Schemas.{Module});

        // Register repositories here:
        // services.AddScoped<I{Entity}Repository, {Entity}Repository>();

        services.AddScoped<IUnitOfWork<I{Module}Module>>(
            sp => sp.GetRequiredService<{Module}DbContext>());

        return services;
    }

    private static IServiceCollection AddMessaging(
        this IServiceCollection services,
        IConfiguration configuration,
        IHostEnvironment environment)
    {
        services.AddIntegrationEventHandlers(Presentation.AssemblyReference.Assembly);
        services.AddDomainEventHandlers(Application.AssemblyReference.Assembly);

        services.AddSqsPolling<ProcessSqsJob>(environment);

        services.AddOptions<OutboxOptions>()
            .Bind(configuration.GetSection("Messaging:Outbox"))
            .ValidateDataAnnotations()
            .ValidateOnStart();
        services.ConfigureOptions<ConfigureProcessOutboxJob<ProcessOutboxJob>>();

        services.AddOptions<InboxOptions>()
            .Bind(configuration.GetSection("Messaging:Inbox"))
            .ValidateDataAnnotations()
            .ValidateOnStart();
        services.ConfigureOptions<ConfigureProcessInboxJob<ProcessInboxJob>>();

        return services;
    }
}
```

### Background Job Classes (Required)

Every module needs these three classes. See the `outbox-inbox` skill for full details.

**File:** `src/Modules/{Module}/Infrastructure/Outbox/ProcessOutboxJob.cs`
```csharp
using System.Reflection;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Modules.{Module}.Domain;
using Modules.{Module}.Infrastructure.Persistence;
using ModularTemplate.Application.FeatureManagement;
using ModularTemplate.Application.Persistence;
using ModularTemplate.Domain;
using ModularTemplate.Infrastructure.Outbox.Job;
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
        dbConnectionFactory, serviceScopeFactory, dateTimeProvider,
        outboxOptions, featureFlagService, logger)
{
    protected override string ModuleName => "{Module}";
    protected override string Schema => Schemas.{Module};
    protected override Assembly HandlersAssembly => Application.AssemblyReference.Assembly;
}
```

**File:** `src/Modules/{Module}/Infrastructure/Inbox/ProcessInboxJob.cs`
```csharp
using System.Reflection;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Modules.{Module}.Domain;
using Modules.{Module}.Infrastructure.Persistence;
using ModularTemplate.Application.FeatureManagement;
using ModularTemplate.Application.Persistence;
using ModularTemplate.Domain;
using ModularTemplate.Infrastructure.Inbox.Job;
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
        dbConnectionFactory, serviceScopeFactory, dateTimeProvider,
        inboxOptions, featureFlagService, logger)
{
    protected override string ModuleName => "{Module}";
    protected override string Schema => Schemas.{Module};
    protected override Assembly HandlersAssembly => Presentation.AssemblyReference.Assembly;
}
```

**File:** `src/Modules/{Module}/Infrastructure/EventBus/ProcessSqsJob.cs`
```csharp
using Amazon.SQS;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using ModularTemplate.Application.EventBus;
using ModularTemplate.Application.FeatureManagement;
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

### Test Projects (Unit)

**File:** `src/Modules/{Module}/test/Domain.Tests/Modules.{Module}.Domain.Tests.csproj`
```xml
<Project Sdk="Microsoft.NET.Sdk">
  <PropertyGroup>
    <IsPackable>false</IsPackable>
    <IsTestProject>true</IsTestProject>
  </PropertyGroup>
  <ItemGroup>
    <PackageReference Include="Microsoft.NET.Test.Sdk" Version="18.0.1" />
    <PackageReference Include="xunit" Version="2.9.3" />
    <PackageReference Include="xunit.runner.visualstudio" Version="3.1.5">
      <PrivateAssets>all</PrivateAssets>
      <IncludeAssets>runtime; build; native; contentfiles; analyzers; buildtransitive</IncludeAssets>
    </PackageReference>
  </ItemGroup>
  <ItemGroup>
    <ProjectReference Include="..\..\Domain\Modules.{Module}.Domain.csproj" />
  </ItemGroup>
</Project>
```

**File:** `src/Modules/{Module}/test/Application.Tests/Modules.{Module}.Application.Tests.csproj`
```xml
<Project Sdk="Microsoft.NET.Sdk">
  <PropertyGroup>
    <IsPackable>false</IsPackable>
    <IsTestProject>true</IsTestProject>
  </PropertyGroup>
  <ItemGroup>
    <PackageReference Include="FluentValidation" Version="12.1.1" />
    <PackageReference Include="Microsoft.NET.Test.Sdk" Version="18.0.1" />
    <PackageReference Include="NSubstitute" Version="5.3.0" />
    <PackageReference Include="xunit" Version="2.9.3" />
    <PackageReference Include="xunit.runner.visualstudio" Version="3.1.5">
      <PrivateAssets>all</PrivateAssets>
      <IncludeAssets>runtime; build; native; contentfiles; analyzers; buildtransitive</IncludeAssets>
    </PackageReference>
  </ItemGroup>
  <ItemGroup>
    <ProjectReference Include="..\..\Domain\Modules.{Module}.Domain.csproj" />
    <ProjectReference Include="..\..\Application\Modules.{Module}.Application.csproj" />
  </ItemGroup>
</Project>
```

**File:** `src/Modules/{Module}/test/Integration/Modules.{Module}.Integration.Tests.csproj`
```xml
<Project Sdk="Microsoft.NET.Sdk">
  <PropertyGroup>
    <IsPackable>false</IsPackable>
    <IsTestProject>true</IsTestProject>
  </PropertyGroup>
  <ItemGroup>
    <PackageReference Include="Bogus" Version="35.6.1" />
    <PackageReference Include="Dapper" Version="2.1.66" />
    <PackageReference Include="Microsoft.AspNetCore.Mvc.Testing" Version="10.0.0" />
    <PackageReference Include="Microsoft.NET.Test.Sdk" Version="18.0.1" />
    <PackageReference Include="Npgsql" Version="9.0.3" />
    <PackageReference Include="Respawn" Version="6.2.1" />
    <PackageReference Include="Testcontainers.PostgreSql" Version="4.3.0" />
    <PackageReference Include="xunit" Version="2.9.3" />
    <PackageReference Include="xunit.runner.visualstudio" Version="3.1.5">
      <PrivateAssets>all</PrivateAssets>
      <IncludeAssets>runtime; build; native; contentfiles; analyzers; buildtransitive</IncludeAssets>
    </PackageReference>
  </ItemGroup>
  <ItemGroup>
    <ProjectReference Include="..\..\Domain\Modules.{Module}.Domain.csproj" />
    <ProjectReference Include="..\..\Application\Modules.{Module}.Application.csproj" />
    <ProjectReference Include="..\..\Infrastructure\Modules.{Module}.Infrastructure.csproj" />
    <ProjectReference Include="..\..\..\..\..\Api\Host.{Module}\ModularTemplate.Api.{Module}.csproj" />
  </ItemGroup>
</Project>
```

### Dedicated API Host (Required)

Each module has its own runnable API host under `src/Api/Host.{Module}/`. This is the executable that runs in production as a separate Fargate task. See `src/Api/Host.SampleOrders/` as the complete reference.

**File:** `src/Api/Host.{Module}/ModularTemplate.Api.{Module}.csproj`
```xml
<Project Sdk="Microsoft.NET.Sdk.Web">
  <PropertyGroup>
    <RootNamespace>ModularTemplate.Api.{Module}</RootNamespace>
  </PropertyGroup>
  <ItemGroup>
    <ProjectReference Include="..\Shared\ModularTemplate.Api.Shared.csproj" />
    <ProjectReference Include="..\..\Common\Infrastructure\ModularTemplate.Infrastructure.csproj" />
    <ProjectReference Include="..\..\Modules\{Module}\Infrastructure\Modules.{Module}.Infrastructure.csproj" />
    <ProjectReference Include="..\..\Modules\{Module}\Presentation\Modules.{Module}.Presentation.csproj" />
  </ItemGroup>
</Project>
```

**File:** `src/Api/Host.{Module}/Program.cs`
```csharp
using Asp.Versioning;
using Modules.{Module}.Infrastructure;
using Modules.{Module}.Infrastructure.Persistence;
using Modules.{Module}.Presentation.Endpoints;
using ModularTemplate.Api.Shared;
using ModularTemplate.Application;
using ModularTemplate.Infrastructure;
using {Module}Application = Modules.{Module}.Application.AssemblyReference;

var builder = WebApplication.CreateBuilder(args);

var databaseConnectionString = builder.Configuration.GetConnectionString("Database")
    ?? throw new InvalidOperationException("Database connection string is required");

var cacheConnectionString = builder.Configuration.GetConnectionString("Cache")
    ?? "localhost:6379";

var moduleEndpoints = new {Module}ModuleEndpoints();

builder.AddModuleHostDefaults("{Module}", databaseConnectionString, cacheConnectionString, moduleEndpoints);
builder.Services.AddCommonApplication([{Module}Application.Assembly]);
builder.Services.AddCommonInfrastructure(builder.Configuration, builder.Environment, databaseConnectionString, cacheConnectionString);
builder.Services.Add{Module}Module(builder.Configuration, builder.Environment, databaseConnectionString);

var app = builder.Build();

app.ApplyMigrations<{Module}DbContext>(builder.Environment, databaseConnectionString);
await app.SeedDataAsync(builder.Configuration);

var apiVersionSet = app.NewApiVersionSet()
    .HasApiVersion(new ApiVersion(1, 0))
    .HasApiVersion(new ApiVersion(2, 0))
    .ReportApiVersions()
    .Build();

app.UseModuleHostDefaults(moduleEndpoints);
moduleEndpoints.MapEndpoints(app, apiVersionSet);

app.Run();

public partial class Program;
```

**File:** `src/Api/Host.{Module}/Properties/launchSettings.json`
```json
{
  "$schema": "http://json.schemastore.org/launchsettings.json",
  "profiles": {
    "http": {
      "commandName": "Project",
      "dotnetRunMessages": true,
      "launchBrowser": true,
      "launchUrl": "swagger",
      "applicationUrl": "http://localhost:500X",
      "environmentVariables": { "ASPNETCORE_ENVIRONMENT": "Development" }
    },
    "https": {
      "commandName": "Project",
      "dotnetRunMessages": true,
      "launchBrowser": true,
      "launchUrl": "swagger",
      "applicationUrl": "https://localhost:510X;http://localhost:500X",
      "environmentVariables": {
        "ASPNETCORE_ENVIRONMENT": "Development",
        "ENCRYPTION_KEY": "MTIzNDU2Nzg5MDEyMzQ1Njc4OTAxMjM0NTY3ODkwMTI="
      }
    }
  }
}
```
> Pick a port not already used by SampleOrders (5001/5101) or SampleSales (5006/5106).

**File:** `src/Api/Host.{Module}/appsettings.json` — copy from `Host.SampleOrders/appsettings.json`, replace all `sampleorders`/`SampleOrders` with your module name.

**File:** `src/Api/Host.{Module}/appsettings.Development.json`
```json
{
  "ConnectionStrings": {
    "Database": "Host=localhost;Database={module_lowercase}_dev;Username=postgres;Password=postgres",
    "Cache": "localhost:6379"
  },
  "Encryption": { "Key": "SGVsbG9Xb3JsZEhlbGxvV29ybGRIZWxsb1dvcmxkMjE=" },
  "Logging": {
    "LogLevel": {
      "Default": "Debug",
      "Microsoft": "Information",
      "Microsoft.EntityFrameworkCore": "Information",
      "Microsoft.EntityFrameworkCore.Database.Command": "Information"
    }
  }
}
```

Create `appsettings.dev.json`, `appsettings.itg.json`, `appsettings.qua.json` following the same pattern as `Host.SampleOrders` — replace database name and SQS/EventBus placeholder values.

**File:** `src/Api/Host.{Module}/Dockerfile` — copy from `Host.SampleOrders/Dockerfile`, replace all `SampleOrders` with `{Module}`.

---

## Step 2: Add to Solution

```bash
dotnet sln add src/Modules/{Module}/Domain/Modules.{Module}.Domain.csproj
dotnet sln add src/Modules/{Module}/Application/Modules.{Module}.Application.csproj
dotnet sln add src/Modules/{Module}/IntegrationEvents/Modules.{Module}.IntegrationEvents.csproj
dotnet sln add src/Modules/{Module}/Infrastructure/Modules.{Module}.Infrastructure.csproj
dotnet sln add src/Modules/{Module}/Presentation/Modules.{Module}.Presentation.csproj
dotnet sln add src/Modules/{Module}/test/Domain.Tests/Modules.{Module}.Domain.Tests.csproj
dotnet sln add src/Modules/{Module}/test/Application.Tests/Modules.{Module}.Application.Tests.csproj
dotnet sln add src/Modules/{Module}/test/Integration/Modules.{Module}.Integration.Tests.csproj
dotnet sln add src/Api/Host.{Module}/ModularTemplate.Api.{Module}.csproj
```

---

## Step 3: Update CI Pipeline

Every module has its own Dockerfile and must be added to the CI build matrix so it gets built and pushed to ECR on merge to main.

**File:** `.github/workflows/build.yml`

Find the `build-images` job's `matrix.module` list and add the new module name:

```yaml
strategy:
  matrix:
    module: [SampleOrders, SampleSales, {Module}]  # add {Module} here
```

This is the only required CI change — the matrix value must match the directory name under `src/Api/Host.{Module}/` exactly (PascalCase).

---

## Step 4: Wire Into the Shared Host (optional)

The dedicated `Host.{Module}` project is the primary executable. The shared `src/Api/Host/` wires all modules together for local development with everything running at once. Add the module there too if you want it included in the all-modules run:

### `src/Api/Host/Program.cs`

Add using statements and register the module following the same pattern as the existing modules (SampleOrders, SampleSales). See the existing Host/Program.cs for exact placement.

### `src/Api/Host/ModularTemplate.Api.csproj`

Add project reference:
```xml
<ProjectReference Include="..\..\Modules\{Module}\Infrastructure\Modules.{Module}.Infrastructure.csproj" />
```

---

---

## Step 4: Generate Initial Migration

Use the dedicated host as the startup project — it has the correct connection string for the module's database.

```bash
export ENCRYPTION_KEY="MTIzNDU2Nzg5MDEyMzQ1Njc4OTAxMjM0NTY3ODkwMTI="

dotnet ef migrations add InitialCreate \
  --project src/Modules/{Module}/Infrastructure \
  --startup-project src/Api/Host.{Module} \
  --context {Module}DbContext \
  --output-dir Persistence/Migrations
```

---

## Step 5: Build and Verify

Run the full verification pipeline (see `verification` skill):

```bash
dotnet build
dotnet test --filter "FullyQualifiedName~{Module}.Domain.Tests|FullyQualifiedName~{Module}.Application.Tests" --no-build -v q
```

Then run convention checks — no `Guid.NewGuid()`, no `DateTime.UtcNow` in handlers, `[DisallowConcurrentExecution]` on all three jobs, `[SensitiveData]` on PII/financial fields.

---

## Next Steps

After the module is scaffolded, use these skills to add features:
- `domain-modeling` — add the first aggregate root entity
- `endpoint` — add CRUD endpoints
- `integration-event` — add cross-module events
- `cross-module-cache` — add cache projections from other modules
- `ef-core-patterns` — configure EF for the entity
- `soft-delete` — add soft delete to the aggregate
- `logging-observability` — add structured logging to handlers
- `scaffold-integration-test` — add HTTP endpoint integration tests
- `scaffold-event-flow-test` — add event producer and consumer tests

---

## Checklist

- [ ] All 5 module projects created (Domain, Application, IntegrationEvents, Infrastructure, Presentation)
- [ ] 3 test projects created (Domain.Tests, Application.Tests, Integration)
- [ ] **Dedicated host project created** at `src/Api/Host.{Module}/` with Program.cs, Dockerfile, launchSettings.json, appsettings.json, appsettings.Development.json, appsettings.dev.json, appsettings.itg.json, appsettings.qua.json
- [ ] `I{Module}Module` marker interface in Domain
- [ ] `AssemblyReference` in Application and Presentation
- [ ] `{Module}DbContext` extends `ModuleDbContext<T>` and implements `IUnitOfWork<I{Module}Module>`
- [ ] `Schemas` class with module schema constant
- [ ] `{Module}Module` static class with `Add{Module}Module` extension method
- [ ] `ProcessOutboxJob`, `ProcessInboxJob`, `ProcessSqsJob` created — `[DisallowConcurrentExecution]` inherited from base classes
- [ ] Both `ProcessOutboxJob` and `ProcessInboxJob` implement `Schema` — required by both abstract base classes
- [ ] `AddSqsPolling`, `ConfigureProcessOutboxJob`, `ConfigureProcessInboxJob` in module registration
- [ ] `{Module}ModuleEndpoints` class implementing `IModuleEndpoints`
- [ ] All projects (including host) added to solution via `dotnet sln add`
- [ ] Migration generated using `--startup-project src/Api/Host.{Module}`
- [ ] **`.github/workflows/build.yml` `matrix.module` updated** to include the new module name
- [ ] Build succeeds, tests pass
