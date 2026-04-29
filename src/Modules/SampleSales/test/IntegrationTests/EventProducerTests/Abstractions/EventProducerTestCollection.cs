using Xunit;

namespace Modules.SampleSales.IntegrationTests.EventProducerTests.Abstractions;

[CollectionDefinition("SampleSalesEventProducer")]
public sealed class EventProducerTestCollection
    : ICollectionFixture<EventProducerTestFixture>;
