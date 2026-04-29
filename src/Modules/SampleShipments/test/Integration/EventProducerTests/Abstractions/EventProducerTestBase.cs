using Xunit;

namespace Modules.SampleShipments.Integration.Tests.EventProducerTests.Abstractions;

[Collection("SampleShipmentsEventProducer")]
[Trait("Category", "Integration")]
public abstract class EventProducerTestBase(EventProducerTestFixture fixture) : IAsyncLifetime
{
    protected readonly EventProducerTestFixture Fixture = fixture;

    public async Task InitializeAsync()
    {
        // Full database reset for event tests — complete isolation required
        await Fixture.ResetDatabaseAsync();
    }

    public Task DisposeAsync() => Task.CompletedTask;
}
