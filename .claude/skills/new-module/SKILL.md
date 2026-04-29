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

        services.AddEmbConsumerWorker<{Module}EmbConsumerWorker>(configuration, environment);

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

**File:** `src/Modules/{Module}/Infrastructure/EventBus/{Module}EmbConsumerWorker.cs`
```csharp
using System.Text.Json;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using ModularTemplate.Infrastructure.EventBus.Emb;
using ModularTemplate.Infrastructure.EventBus.EventBridge.Consumer;

namespace Modules.{Module}.Infrastructure.EventBus;

internal sealed class {Module}EmbConsumerWorker(
    IEventReceiverFactory receiverFactory,
    IServiceScopeFactory scopeFactory,
    IOptions<EmbConsumerOptions> options,
    ILogger<{Module}EmbConsumerWorker> logger)
    : EmbConsumerWorkerBase(receiverFactory, scopeFactory, options, logger)
{
    protected override void RegisterHandlers(IEventReceiver receiver)
    {
        // Register one handler per integration event this module subscribes to.
        // The string must match [EventDetailType] on the integration event record
        // AND the event_subscriptions list in terraform/sample-{module-kebab}/variables.tf.
        // Example:
        // receiver.RegisterEventHandler<JsonElement>("mt.sampleOrders.orderPlaced", Dispatch);
    }
}
```

> **Option B — Direct SQS polling (non-EventBridge queues):** If this module consumes a queue that is NOT connected to EventBridge (e.g. a third-party or legacy queue), use `ProcessSqsJob` instead:
> ```csharp
> [DisallowConcurrentExecution]
> internal sealed class ProcessSqsJob(
>     IAmazonSQS sqsClient, IEventDispatcher eventDispatcher,
>     IOptions<SqsConsumerOptions> options, IFeatureFlagService featureFlagService,
>     ILogger<ProcessSqsJob> logger)
>     : SqsPollingJobBase(sqsClient, eventDispatcher, options, featureFlagService, logger)
> {
>     protected override string ModuleName => "{Module}";
> }
> ```
> And swap `AddEmbConsumerWorker` for `AddSqsPolling<ProcessSqsJob>(configuration, environment)` in the module registration.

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

> **Verify the solution-folder grouping in `ModularTemplate.Api.sln`.** Open the .sln in Visual Studio (or grep) and confirm the new module's projects appear directly under a single `{Module}` solution folder, with the test projects under a single `test` sub-folder — matching how `SampleOrders` and `SampleSales` are structured. If you see intermediate solution folders named `Application`, `Domain`, `Infrastructure`, `IntegrationEvents`, or `Presentation` wrapping individual projects, those are extra grouping nodes that need to be removed (the .sln has separate `Project("{2150E333-...}") = "Application", "Application", ...` declarations and `NestedProjects` entries that route the .csproj through them — both must go). This typically happens when projects are added via Visual Studio's "Add → New Solution Folder" UI instead of `dotnet sln add`.

---

## Step 3: Update CI Build Pipeline

Every module has its own Dockerfile and must be added to the CI build matrix so it gets built and pushed to ECR on merge to main.

**File:** `.github/workflows/build.yml`

Find the `build-images` job's `matrix.module` list and add the new module name:

```yaml
strategy:
  matrix:
    module: [SampleOrders, SampleSales, {Module}]  # add {Module} here
```

The matrix value must match the directory name under `src/Api/Host.{Module}/` exactly (PascalCase).

---

## Step 4: Add the Module to the Full Deployment Pipeline

Without this step the image gets built and pushed to ECR but never reaches ECS — there is no deploy job for the new module. Symptom: builds succeed forever, the service never appears in AWS.

**File:** `.github/workflows/deploy.yml`

Append a new deploy job after the last existing module's deploy block. Copy `deploy-sample-orders` exactly, then replace every occurrence of `sample-orders` / `sampleorders` with the kebab/lowercase form of `{Module}`:

```yaml
  # ============================================================
  # 6c. {Module} service
  # ============================================================
  deploy-{module-kebab}:
    name: Deploy {module-kebab} [${{ needs.setup.outputs.environment }}]
    needs: [setup, run-migrations]
    runs-on: ubuntu-latest
    environment: ${{ needs.setup.outputs.environment }}
    permissions:
      id-token: write
      contents: read
    env:
      ENV: ${{ needs.setup.outputs.environment }}
    steps:
      - uses: actions/checkout@v4

      - name: Configure AWS credentials (OIDC)
        uses: aws-actions/configure-aws-credentials@v4
        with:
          role-to-assume: ${{ vars.AWS_DEPLOY_ROLE_ARN }}
          aws-region: ${{ env.AWS_REGION }}

      - uses: hashicorp/setup-terraform@v3
        with:
          terraform_version: ${{ env.TF_VERSION }}

      - name: Resolve image URI
        id: image
        run: |
          echo "uri=${{ env.ECR_REGISTRY }}/modular-api-{module-lowercase}:${{ needs.setup.outputs.image_sha }}" >> $GITHUB_OUTPUT

      - name: Init
        working-directory: terraform/sample-{module-kebab}
        run: |
          terraform init \
            -backend-config="bucket=${{ env.TF_STATE_BUCKET }}" \
            -backend-config="key=sample-{module-kebab}/${{ env.ENV }}/terraform.tfstate" \
            -backend-config="region=${{ env.AWS_REGION }}" \
            -backend-config="dynamodb_table=${{ env.TF_STATE_LOCK_TABLE }}"

      - name: Apply
        working-directory: terraform/sample-{module-kebab}
        run: |
          terraform apply \
            -var-file="config/${{ env.ENV }}.tfvars" \
            -var="container_image=${{ steps.image.outputs.uri }}" \
            -var="state_bucket=${{ env.TF_STATE_BUCKET }}" \
            -auto-approve
```

Notes:
- `needs: [setup, run-migrations]` — runs in parallel with the other module deploys, after migrations complete
- `id-token: write` — required for OIDC. Do not switch to static credentials
- `terraform/sample-{module-kebab}/` — must exist (Step 6) or `terraform init` fails

---

## Step 5: Update the Per-Module Fast-Deploy Workflow

The fast deploy path (no Terraform re-run, just an ECS task definition update) lives here. Three places need the new module added — missing any one of them silently excludes it from a deploy that "looks like" it included everything.

**File:** `.github/workflows/deploy-module.yml`

1. **Manual trigger options list** — so the module appears in the dropdown:
```yaml
options:
  - SampleOrders
  - SampleSales
  - {Module}      # add here
  - All
```

2. **"All" expansion (manual trigger)**:
```bash
echo 'modules=["SampleOrders","SampleSales","{Module}"]' >> $GITHUB_OUTPUT
```

3. **Auto-deploy expansion (workflow_run trigger)** — same JSON array:
```bash
echo 'modules=["SampleOrders","SampleSales","{Module}"]' >> $GITHUB_OUTPUT
```

> **Verify** the `workflow_run.workflows` value matches the actual `name:` field of `build.yml` exactly. A name mismatch silently disables auto-deploy and produces zero error output.

---

## Step 6: Create the Terraform Service Layer

The module needs its own Terraform layer to provision ALB, ECS service, Route53 record, SQS queue, and EventBridge rule. The service has no AWS infrastructure until this layer exists — the deploy.yml job from Step 4 will fail at `terraform init`.

**Action:** copy the entire `terraform/sample-orders/` directory to `terraform/sample-{module-kebab}/` (including `config/`).

Then make the following edits — these are the only module-specific values:

**`terraform/sample-{module-kebab}/main.tf`** — replace in both `module "event_integration"` and `module "domain"` blocks:
```hcl
service_name = "sample-{module-kebab}"          # was "sample-orders"
dns_subdomain = "sample-{module-kebab}-${var.environment}"   # was "sample-orders-..."
```

**`terraform/sample-{module-kebab}/locals.tf`** — replace the tag:
```hcl
Service = "sample-{module-kebab}"   # was "sample-orders"
```

**`terraform/sample-{module-kebab}/config/{dev,qua,prod}.tfvars`** — for each environment file:
- `container_image` — change `modular-api-sampleorders` → `modular-api-{module-lowercase}`
- `event_subscriptions` — set to the EventBridge `detail-type` values this module subscribes to. **These strings must exactly match the ones registered in `{Module}EmbConsumerWorker.RegisterHandlers()`.** Example: `["mt.sampleOrders.orderPlaced"]`

> The EventBridge bus itself is created by `terraform/core/` — it is shared across all modules and requires no action here.

**Files unchanged:** `data.tf`, `variables.tf`, `outputs.tf`, `providers.tf` — these reference variables only, no module-specific values. Copy as-is.

---

## Step 7: Wire the Module into Core Infrastructure

Two existing Terraform layers need the new module added. These edits are tiny but each one, missed, breaks a deploy in a different way.

**Files:** `terraform/core/variables.tf` AND `terraform/core/config/dev.tfvars`

ECR repositories are account-wide and only created in dev (where `create_ecr_repos = true`). Other environments reuse them. Update **two** places to keep them in sync:

In `terraform/core/variables.tf` (the default for `ecr_repository_names`):
```hcl
default = ["modular-api-sampleorders", "modular-api-samplesales", "modular-api-{module-lowercase}"]
```

In `terraform/core/config/dev.tfvars` (the explicit override that actually creates the repos):
```tfvars
ecr_repository_names = ["modular-api-sampleorders", "modular-api-samplesales", "modular-api-{module-lowercase}"]
```

> Do NOT add `ecr_repository_names` to `qua.tfvars` or `prod.tfvars` — they have `create_ecr_repos = false` and reuse the dev-created repos. Adding the var there is harmless but misleading.

Without this, `build.yml` pushes to a non-existent ECR repository and the push step fails.

**File:** `terraform/core-migration/migration-run/main.tf`

Append a third `dotnet ef database update` block to the migration runner so the new DbContext gets migrated on every deploy:

```hcl
command = <<-EOT
  dotnet ef database update \
    --project src/Modules/SampleOrders/Infrastructure \
    --startup-project src/Api/Host.SampleOrders \
    --no-build \
    --context OrdersDbContext

  dotnet ef database update \
    --project src/Modules/SampleSales/Infrastructure \
    --startup-project src/Api/Host.SampleSales \
    --no-build \
    --context SampleDbContext

  dotnet ef database update \
    --project src/Modules/{Module}/Infrastructure \
    --startup-project src/Api/Host.{Module} \
    --no-build \
    --context {Module}DbContext
EOT
```

Without this, the new module's tables are never created in deployed environments — the service starts, then crashes on the first DB query.

---

## Step 8: Wire Into the Shared Host (optional)

The dedicated `Host.{Module}` project is the primary executable. The shared `src/Api/Host/` wires all modules together for local development with everything running at once. Add the module there too if you want it included in the all-modules run:

### `src/Api/Host/Program.cs`

Add using statements and register the module following the same pattern as the existing modules (SampleOrders, SampleSales). See the existing Host/Program.cs for exact placement.

### `src/Api/Host/ModularTemplate.Api.csproj`

Add project reference:
```xml
<ProjectReference Include="..\..\Modules\{Module}\Infrastructure\Modules.{Module}.Infrastructure.csproj" />
```

---

## Step 9: Generate Initial Migration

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

## Step 10: Build and Verify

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
- [ ] `ProcessOutboxJob`, `ProcessInboxJob` created — `[DisallowConcurrentExecution]` inherited from base classes
- [ ] `{Module}EmbConsumerWorker` created extending `EmbConsumerWorkerBase`, handlers registered in `RegisterHandlers()` with detail-type strings matching `event_subscriptions` in tfvars
- [ ] Both `ProcessOutboxJob` and `ProcessInboxJob` implement `Schema` — required by both abstract base classes
- [ ] `AddEmbConsumerWorker`, `ConfigureProcessOutboxJob`, `ConfigureProcessInboxJob` in module registration
- [ ] `{Module}ModuleEndpoints` class implementing `IModuleEndpoints`
- [ ] All projects (including host) added to solution via `dotnet sln add`
- [ ] **`.sln` solution-folder grouping verified** — projects appear directly under the `{Module}` folder (and tests under `test/`) with no intermediate `Application`/`Domain`/`Infrastructure`/etc. solution folders, matching SampleOrders/SampleSales
- [ ] Migration generated using `--startup-project src/Api/Host.{Module}`
- [ ] Build succeeds, tests pass

### Deployment & Infrastructure (required before the module can run anywhere outside localhost)

- [ ] **`.github/workflows/build.yml` `matrix.module`** — new module name added (PascalCase, must match host directory)
- [ ] **`.github/workflows/deploy.yml`** — `deploy-{module-kebab}` job added (mirrors `deploy-sample-orders`, `needs: [setup, run-migrations]`, OIDC auth)
- [ ] **`.github/workflows/deploy-module.yml`** — module added in three places: manual options list, "All" expansion (manual path), "All" expansion (workflow_run path)
- [ ] **`terraform/sample-{module-kebab}/`** — directory copied from `sample-orders`, `service_name` / `dns_subdomain` / tags replaced, `event_subscriptions` set to the same detail-type strings registered in `{Module}EmbConsumerWorker.RegisterHandlers()`, `container_image` updated in all three tfvars (EventBridge bus is created by `core/` — no action needed here)
- [ ] **`terraform/core/variables.tf` + `terraform/core/config/dev.tfvars`** — `ecr_repository_names` includes `modular-api-{module-lowercase}` (default in variables.tf and explicit override in dev.tfvars only — qua/prod reuse dev-created repos)
- [ ] **`terraform/core-migration/migration-run/main.tf`** — third `dotnet ef database update` block added for the new `{Module}DbContext`
