using Microsoft.Extensions.DependencyInjection;
using ModularTemplate.Application.Caching;
using ModularTemplate.Application.EventBus;
using Modules.SampleShipments.Domain.OrderCache;
using Modules.SampleShipments.Integration.Tests.Shared;
using Npgsql;
using Quartz;

namespace Modules.SampleShipments.Integration.Tests.EventProducerTests.Abstractions;

/// <summary>
/// Fixture for event producer tests.
/// Replaces the real IEventBus with a SpyEventBus so events are captured, not dispatched.
/// Includes the messaging schema in Respawn so outbox messages are reset between tests.
/// </summary>
public class EventProducerTestFixture : SampleShipmentsTestFixtureBase
{
    public SpyEventBus Spy { get; } = new();

    // Deterministic test order ID for producer tests
    public static readonly Guid TestOrderId = new("00000003-0000-0000-0000-000000000001");
    public static readonly Guid TestCustomerId = new("00000004-0000-0000-0000-000000000001");

    protected override string[] GetSchemasToInclude()
        => ["shipments", "cache", "messaging"];

    protected override void ConfigureTestServices(IServiceCollection services)
    {
        // Replace real event bus with spy — captures events without dispatching
        services.AddSingleton<IEventBus>(Spy);
    }

    public override async Task ResetDatabaseAsync()
    {
        await base.ResetDatabaseAsync();
        Spy.Clear();
    }

    protected override async Task SeedReferenceDataAsync(IServiceScope scope)
    {
        var cacheWriter = scope.ServiceProvider.GetRequiredService<IOrderCacheWriter>();
        var cacheWriteScope = scope.ServiceProvider.GetRequiredService<ICacheWriteScope>();

        using (cacheWriteScope.AllowWrites())
        {
            // UpsertAsync is idempotent — safe to call on every reset
            await cacheWriter.UpsertAsync(new OrderCache
            {
                RefOrderId = TestOrderId,
                CustomerId = TestCustomerId,
                Status = "Pending",
                ShipToName = "Event Test User",
                ShipToAddressLine1 = "456 Event St",
                ShipToAddressLine2 = null,
                ShipToCity = "Chicago",
                ShipToState = "IL",
                ShipToPostalCode = "60601",
                ShipToCountry = "US",
                OrderedAtUtc = DateTime.UtcNow.AddDays(-1),
                LastSyncedAtUtc = DateTime.UtcNow
            });
        }
    }

    /// <summary>
    /// Triggers the ProcessOutboxJob and polls until all outbox messages are processed
    /// (or 5 seconds have elapsed).
    /// </summary>
    public async Task FlushOutboxAsync()
    {
        var schedulerFactory = Services.GetRequiredService<ISchedulerFactory>();
        var scheduler = await schedulerFactory.GetScheduler();

        var jobKey = new JobKey("Modules.SampleShipments.Infrastructure.Outbox.ProcessOutboxJob");
        await scheduler.TriggerJob(jobKey);

        await using var conn = new NpgsqlConnection(ResolvedConnectionString);
        await conn.OpenAsync();

        for (var i = 0; i < 50; i++)
        {
            await Task.Delay(100);
            await using var cmd = new NpgsqlCommand(
                "SELECT COUNT(*) FROM messaging.outbox_messages WHERE processed_on_utc IS NULL", conn);
            var pending = (long)(await cmd.ExecuteScalarAsync())!;
            if (pending == 0) return;
        }
    }
}
