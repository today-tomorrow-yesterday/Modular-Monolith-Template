using MediatR;
using Microsoft.Extensions.DependencyInjection;
using Modules.SampleOrders.Application.Customers.CreateCustomer;
using Modules.SampleOrders.Integration.Tests.Shared;
using ModularTemplate.Application.EventBus;
using Npgsql;
using Quartz;

namespace Modules.SampleOrders.Integration.Tests.EventProducerTests.Abstractions;

/// <summary>
/// Fixture for SampleOrders event producer tests.
/// Replaces the real IEventBus with a SpyEventBus so events are captured, not dispatched.
/// Includes the messaging schema in Respawn so outbox messages are reset between tests.
/// Seeds a test customer for use in order creation.
/// </summary>
public class EventProducerTestFixture : SampleOrdersTestFixtureBase
{
    public SpyEventBus Spy { get; } = new();

    public Guid TestCustomerId { get; private set; }

    protected override string[] GetSchemasToInclude()
        => ["orders", "cache", "messaging"];

    protected override void ConfigureTestServices(IServiceCollection services)
    {
        services.AddSingleton<IEventBus>(Spy);
    }

    public override async Task ResetDatabaseAsync()
    {
        await base.ResetDatabaseAsync();
        Spy.Clear();
    }

    protected override async Task SeedReferenceDataAsync(IServiceScope scope)
    {
        var sender = scope.ServiceProvider.GetRequiredService<ISender>();
        var result = await sender.Send(new CreateCustomerCommand(
            FirstName: "Event",
            MiddleName: null,
            LastName: "TestUser",
            Email: "event.testuser@example.com"));

        TestCustomerId = result.Value;
    }

    /// <summary>
    /// Triggers the ProcessOutboxJob and polls until all pending outbox messages are processed
    /// (or 5 seconds have elapsed).
    /// </summary>
    public async Task FlushOutboxAsync()
    {
        var schedulerFactory = Services.GetRequiredService<ISchedulerFactory>();
        var scheduler = await schedulerFactory.GetScheduler();

        var jobKey = new JobKey("Modules.SampleOrders.Infrastructure.Outbox.ProcessOutboxJob");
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
