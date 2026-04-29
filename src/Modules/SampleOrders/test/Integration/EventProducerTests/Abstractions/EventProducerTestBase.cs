using Xunit;

namespace Modules.SampleOrders.Integration.Tests.EventProducerTests.Abstractions;

[Collection("SampleOrdersEventProducer")]
[Trait("Category", "Integration")]
public abstract class EventProducerTestBase(EventProducerTestFixture fixture) : IAsyncLifetime
{
    protected readonly EventProducerTestFixture Fixture = fixture;

    public async Task InitializeAsync()
    {
        await Fixture.ResetDatabaseAsync();
    }

    public Task DisposeAsync() => Task.CompletedTask;
}
