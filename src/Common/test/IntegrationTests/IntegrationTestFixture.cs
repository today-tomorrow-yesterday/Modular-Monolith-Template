using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Npgsql;
using Respawn;
using Respawn.Graph;
using Testcontainers.PostgreSql;
using Xunit;

namespace ModularTemplate.IntegrationTests;

// Universal base for integration tests. Boots the real app via Program.cs,
// applies migrations (Development environment), and resets the database
// between tests via Respawn.
//
// Database resolution order:
//   1. TEST_DB_CONNECTION env var (CI or local docker-compose override)
//   2. Testcontainers — spins up postgres:16-alpine automatically
//
// Module fixtures override virtual methods to:
// - Register fake services (ConfigureTestServices)
// - Specify which schemas to clean (GetSchemasToInclude)
// - Seed reference data at startup and after each Respawn reset (SeedReferenceDataAsync)
public class IntegrationTestFixture<TEntryPoint> : WebApplicationFactory<TEntryPoint>, IAsyncLifetime
    where TEntryPoint : class
{
    private Respawner? _respawner;
    private string? _resolvedConnectionString;
    private PostgreSqlContainer? _dbContainer;
    private string? _containerConnectionString;

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.UseEnvironment("Development");

        // Inject Testcontainers connection string before the app builds its DbContext.
        // _containerConnectionString is set in InitializeAsync before Services is accessed.
        if (_containerConnectionString is not null)
        {
            builder.UseSetting("ConnectionStrings:Database", _containerConnectionString);
        }

        // Cache — fallback to in-memory when Redis is unavailable
        builder.UseSetting("ConnectionStrings:Cache", "localhost:6379,abortConnect=false");

        // Encryption — deterministic test key
        const string testKey = "8LQDTJ33CPbaageGk/STuqnge2ZJd/Q+rwvEGbE1X7E=";
        builder.UseSetting("Encryption:Key", testKey);
        Environment.SetEnvironmentVariable("ENCRYPTION_KEY", testKey);

        // Messaging — placeholders so options validation passes
        builder.UseSetting("Messaging:EmbProducer:EventBus", "test-event-bus");
        builder.UseSetting("Messaging:SqsConsumer:SqsQueueUrl",
            "https://sqs.us-east-1.amazonaws.com/000000000000/test-queue");

        // Seeding — disabled, tests seed their own data
        builder.UseSetting("Seeding:Enabled", "false");

        // Disable AWS Secrets Manager in tests — use local appsettings connection strings
        builder.UseSetting("Secrets:UseAws", "false");

        // Enable outbox/inbox so event flow tests can trigger them manually
        builder.UseSetting("Features:Infrastructure:Outbox", "true");
        builder.UseSetting("Features:Infrastructure:Inbox", "true");

        // Set very long polling intervals so Quartz never auto-fires between tests.
        // Producer tests trigger the outbox job explicitly via FlushOutboxAsync.
        // The inbox job also holds FOR UPDATE locks on messaging.inbox_messages, so its
        // interval must also be suppressed to prevent Respawn DELETE from blocking.
        builder.UseSetting("Messaging:Outbox:IntervalInSeconds", "3600");
        builder.UseSetting("Messaging:Inbox:IntervalInSeconds", "3600");

        // Module-specific service overrides
        builder.ConfigureTestServices(ConfigureTestServices);
    }

    public async Task InitializeAsync()
    {
        // Connection string resolution order:
        //   1. TEST_DB_CONNECTION env var (CI or explicit override)
        //   2. appsettings.Development.json in test bin directory (local dev — no Docker needed)
        //   3. Testcontainers — spins up postgres:16-alpine (CI fallback when Docker is available)
        if (Environment.GetEnvironmentVariable("TEST_DB_CONNECTION") is null
            && ReadAppsettingsConnectionString() is null)
        {
            _dbContainer = new PostgreSqlBuilder("postgres:16-alpine")
                .Build();
            await _dbContainer.StartAsync();
            _containerConnectionString = _dbContainer.GetConnectionString();
        }

        // Build the app — triggers Program.cs (config, DI, migrations).
        // ConfigureWebHost above injects _containerConnectionString before this point.
        _ = Services;

        _resolvedConnectionString = ResolveConnectionString(
            Services.GetRequiredService<IConfiguration>());

        await InitializeRespawnerAsync();

        // Seed reference data once at collection startup so endpoint tests that do
        // NOT call ResetDatabaseAsync() still have their baseline data available.
        using var scope = Services.CreateScope();
        await SeedReferenceDataAsync(scope);
    }

    public new async Task DisposeAsync()
    {
        await base.DisposeAsync();

        if (_dbContainer is not null)
        {
            await _dbContainer.DisposeAsync();
        }
    }

    public virtual async Task ResetDatabaseAsync()
    {
        if (_respawner is not null)
        {
            await using var connection = new NpgsqlConnection(_resolvedConnectionString);
            await connection.OpenAsync();
            await _respawner.ResetAsync(connection);
        }

        using var scope = Services.CreateScope();
        await SeedReferenceDataAsync(scope);
    }

    // The database connection string resolved by the app's config pipeline.
    // Available after InitializeAsync. Used by module fixtures for Respawn on additional databases.
    protected string ResolvedConnectionString
        => _resolvedConnectionString
           ?? throw new InvalidOperationException("Connection string not yet resolved. Call after InitializeAsync.");

    // Override to register module-specific fakes
    protected virtual void ConfigureTestServices(IServiceCollection services) { }

    // Override to resolve a module-specific connection string from config.
    // Checks TEST_DB_CONNECTION env var first (CI override), then reads from
    // the app's config pipeline (appsettings.json / appsettings.Development.json).
    protected virtual string ResolveConnectionString(IConfiguration configuration)
        => Environment.GetEnvironmentVariable("TEST_DB_CONNECTION")
           ?? configuration.GetConnectionString("Database")
           ?? throw new InvalidOperationException(
               "No database connection string found. Set TEST_DB_CONNECTION env var " +
               "or ensure ConnectionStrings:Database exists in appsettings.");

    // Override to specify which schemas Respawn should clean
    protected virtual string[] GetSchemasToInclude()
        => ["public"];

    // Override to seed reference data at startup and after each Respawn reset.
    // Implementations must be idempotent — use AnyAsync checks with fixed GUIDs.
    protected virtual Task SeedReferenceDataAsync(IServiceScope scope)
        => Task.CompletedTask;

    private static string? ReadAppsettingsConnectionString()
    {
        var env = Environment.GetEnvironmentVariable("ASPNETCORE_ENVIRONMENT") ?? "Development";
        var config = new Microsoft.Extensions.Configuration.ConfigurationBuilder()
            .SetBasePath(AppContext.BaseDirectory)
            .AddJsonFile("appsettings.json", optional: true)
            .AddJsonFile($"appsettings.{env}.json", optional: true)
            .Build();
        return config.GetConnectionString("Database");
    }

    private async Task InitializeRespawnerAsync()
    {
        await using var connection = new NpgsqlConnection(_resolvedConnectionString);
        await connection.OpenAsync();

        _respawner = await Respawner.CreateAsync(connection, new RespawnerOptions
        {
            DbAdapter = DbAdapter.Postgres,
            SchemasToInclude = GetSchemasToInclude(),
            TablesToIgnore = [new Table("migrations", "__EFMigrationsHistory")]
        });
    }
}
