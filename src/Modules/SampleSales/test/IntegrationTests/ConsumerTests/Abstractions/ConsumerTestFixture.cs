using Modules.SampleSales.IntegrationTests.Shared;

namespace Modules.SampleSales.IntegrationTests.ConsumerTests.Abstractions;

/// <summary>
/// Fixture for SampleSales consumer tests.
/// Boots the SampleSales host for handler resolution.
/// Cleans sample and cache schemas between tests.
/// </summary>
public class ConsumerTestFixture : SampleSalesTestFixtureBase
{
    protected override string[] GetSchemasToInclude()
        => ["sample", "cache", "messaging"];
}
