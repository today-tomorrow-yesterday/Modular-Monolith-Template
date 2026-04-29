using Modules.SampleSales.IntegrationTests.Shared;

namespace Modules.SampleSales.IntegrationTests.Abstractions;

/// <summary>
/// Collection fixture for SampleSales module integration tests.
/// Boots the SampleSales dedicated host (Host.SampleSales).
/// </summary>
[CollectionDefinition(nameof(IntegrationTestCollection))]
public sealed class IntegrationTestCollection : ICollectionFixture<SampleSalesTestFixtureBase>;
