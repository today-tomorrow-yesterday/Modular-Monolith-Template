using Microsoft.Extensions.DependencyInjection;
using Modules.SampleSales.IntegrationTests.Shared;
using ModularTemplate.Application.EventBus;
using Npgsql;
using Quartz;

namespace Modules.SampleSales.IntegrationTests.EventProducerTests.Abstractions;

/// <summary>
/// Fixture for SampleSales event producer tests.
/// Replaces the real IEventBus with a SpyEventBus so events are captured, not dispatched.
/// Includes the messaging schema in Respawn so outbox messages are reset between tests.
/// </summary>
public class EventProducerTestFixture : SampleSalesTestFixtureBase
{
    public SpyEventBus Spy { get; } = new();

    protected override string[] GetSchemasToInclude()
        => ["sample", "cache", "messaging"];

    protected override void ConfigureTestServices(IServiceCollection services)
    {
        services.AddSingleton<IEventBus>(Spy);
    }

    public override async Task ResetDatabaseAsync()
    {
        await base.ResetDatabaseAsync();
        Spy.Clear();
    }

    /// <summary>
    /// Triggers the ProcessOutboxJob and polls until all pending outbox messages are processed
    /// (or 5 seconds have elapsed).
    /// </summary>
    public async Task FlushOutboxAsync()
    {
        var schedulerFactory = Services.GetRequiredService<ISchedulerFactory>();
        var scheduler = await schedulerFactory.GetScheduler();

        var jobKey = new JobKey("Modules.SampleSales.Infrastructure.Outbox.ProcessOutboxJob");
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
