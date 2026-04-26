using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Npgsql;
using Respawn;
using Respawn.Graph;
using Xunit;

namespace Modules.SampleShipments.Integration.Tests.Shared;

/// <summary>
/// Base test fixture for SampleShipments integration tests.
/// Boots the SampleShipments dedicated host (Host.SampleShipments/Program.cs),
/// applies migrations, and resets the database between tests via Respawn.
/// </summary>
public class SampleShipmentsTestFixtureBase : WebApplicationFactory<Program>, IAsyncLifetime
{
    private Respawner? _respawner;
    private string? _resolvedConnectionString;

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.UseEnvironment("Development");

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

        // Disable AWS Secrets Manager in tests
        builder.UseSetting("Secrets:UseAws", "false");

        // Enable outbox/inbox so event flow tests can trigger them manually
        builder.UseSetting("Features:Infrastructure:Outbox", "true");
        builder.UseSetting("Features:Infrastructure:Inbox", "true");

        // Module-specific service overrides
        builder.ConfigureTestServices(ConfigureTestServices);
    }

    public async Task InitializeAsync()
    {
        // Build the app — triggers Program.cs (config, DI, migrations)
        _ = Services;

        _resolvedConnectionString = ResolveConnectionString(
            Services.GetRequiredService<IConfiguration>());

        await InitializeRespawnerAsync();

        // Seed reference data once at collection startup
        using var scope = Services.CreateScope();
        await SeedReferenceDataAsync(scope);
    }

    public new async Task DisposeAsync()
    {
        await base.DisposeAsync();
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

    /// <summary>
    /// The resolved database connection string. Available after InitializeAsync.
    /// </summary>
    public string ResolvedConnectionString
        => _resolvedConnectionString
           ?? throw new InvalidOperationException("Connection string not yet resolved. Call after InitializeAsync.");

    protected virtual void ConfigureTestServices(IServiceCollection services) { }

    protected virtual string ResolveConnectionString(IConfiguration configuration)
        => Environment.GetEnvironmentVariable("TEST_DB_CONNECTION")
           ?? configuration.GetConnectionString("Database")
           ?? throw new InvalidOperationException(
               "No database connection string found for SampleShipments. " +
               "Set TEST_DB_CONNECTION env var or ensure ConnectionStrings:Database exists in appsettings.");

    protected virtual string[] GetSchemasToInclude()
        => ["shipments", "cache"];

    protected virtual Task SeedReferenceDataAsync(IServiceScope scope)
        => Task.CompletedTask;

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
