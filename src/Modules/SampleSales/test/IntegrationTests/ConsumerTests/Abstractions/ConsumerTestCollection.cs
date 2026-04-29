using Xunit;

namespace Modules.SampleSales.IntegrationTests.ConsumerTests.Abstractions;

[CollectionDefinition("SampleSalesConsumers")]
public sealed class ConsumerTestCollection
    : ICollectionFixture<ConsumerTestFixture>;
