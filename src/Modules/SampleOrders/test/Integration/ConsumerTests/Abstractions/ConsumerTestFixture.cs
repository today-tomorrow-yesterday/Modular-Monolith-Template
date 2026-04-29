using Modules.SampleOrders.Integration.Tests.Shared;

namespace Modules.SampleOrders.Integration.Tests.ConsumerTests.Abstractions;

/// <summary>
/// Fixture for SampleOrders consumer tests.
/// Boots the SampleOrders host for handler resolution.
/// Cleans orders and cache schemas between tests.
/// </summary>
public class ConsumerTestFixture : SampleOrdersTestFixtureBase
{
    protected override string[] GetSchemasToInclude()
        => ["orders", "cache", "messaging"];
}
