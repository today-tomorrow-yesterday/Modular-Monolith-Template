using Modules.SampleShipments.Integration.Tests.Shared;

namespace Modules.SampleShipments.Integration.Tests.ConsumerTests.Abstractions;

/// <summary>
/// Fixture for SampleShipments consumer tests.
/// Boots the SampleShipments host for handler resolution.
/// Cleans shipments, cache, and messaging schemas between tests.
/// </summary>
public class ConsumerTestFixture : SampleShipmentsTestFixtureBase
{
    protected override string[] GetSchemasToInclude()
        => ["shipments", "cache", "messaging"];
}
