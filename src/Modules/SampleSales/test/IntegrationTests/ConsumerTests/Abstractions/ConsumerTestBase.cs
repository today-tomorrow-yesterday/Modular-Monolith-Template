using Xunit;

namespace Modules.SampleSales.IntegrationTests.ConsumerTests.Abstractions;

[Collection("SampleSalesConsumers")]
[Trait("Category", "Integration")]
public abstract class ConsumerTestBase(ConsumerTestFixture fixture) : IAsyncLifetime
{
    protected readonly ConsumerTestFixture Fixture = fixture;

    public async Task InitializeAsync()
    {
        await Fixture.ResetDatabaseAsync();
    }

    public Task DisposeAsync() => Task.CompletedTask;
}
