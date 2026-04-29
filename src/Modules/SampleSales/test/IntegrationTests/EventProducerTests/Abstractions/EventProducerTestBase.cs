using Xunit;

namespace Modules.SampleSales.IntegrationTests.EventProducerTests.Abstractions;

[Collection("SampleSalesEventProducer")]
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
