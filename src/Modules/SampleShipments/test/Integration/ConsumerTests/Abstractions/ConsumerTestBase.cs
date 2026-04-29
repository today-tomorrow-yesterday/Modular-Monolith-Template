using Xunit;

namespace Modules.SampleShipments.Integration.Tests.ConsumerTests.Abstractions;

[Collection("SampleShipmentsConsumers")]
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
