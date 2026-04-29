using Xunit;

namespace Modules.SampleShipments.Integration.Tests.ConsumerTests.Abstractions;

[CollectionDefinition("SampleShipmentsConsumers")]
public sealed class ConsumerTestCollection
    : ICollectionFixture<ConsumerTestFixture>;
