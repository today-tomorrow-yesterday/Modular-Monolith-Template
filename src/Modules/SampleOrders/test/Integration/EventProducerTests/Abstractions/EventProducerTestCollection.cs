using Xunit;

namespace Modules.SampleOrders.Integration.Tests.EventProducerTests.Abstractions;

[CollectionDefinition("SampleOrdersEventProducer")]
public sealed class EventProducerTestCollection
    : ICollectionFixture<EventProducerTestFixture>;
