using Xunit;

namespace Modules.SampleShipments.Integration.Tests.EndpointTests.Abstractions;

[Collection("SampleShipmentsEndpoint")]
[Trait("Category", "Integration")]
public abstract class SampleShipmentsEndpointTestBase(
    SampleShipmentsEndpointTestFixture fixture) : IAsyncLifetime
{
    protected readonly SampleShipmentsEndpointTestFixture Fixture = fixture;
    protected readonly HttpClient Client = fixture.CreateClient();

    // InitializeAsync does NOT reset the database — reference data is seeded once
    // at collection startup. Resetting here would destroy shared reference data
    // and affect all tests in the collection.
    public Task InitializeAsync() => Task.CompletedTask;

    public async Task DisposeAsync()
    {
        await CleanupTestDataAsync();
        Client.Dispose();
    }

    // Override to delete only the data this test created.
    // Use raw SQL to target specific rows by ID.
    // Do NOT truncate entire tables — that destroys shared reference data.
    protected virtual Task CleanupTestDataAsync() => Task.CompletedTask;
}
