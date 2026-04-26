using Xunit;

namespace Modules.SampleShipments.Integration.Tests.EventProducerTests.Abstractions;

[CollectionDefinition("SampleShipmentsEventProducer")]
public sealed class EventProducerTestCollection
    : ICollectionFixture<EventProducerTestFixture>;
