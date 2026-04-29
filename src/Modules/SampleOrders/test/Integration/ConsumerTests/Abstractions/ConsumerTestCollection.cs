using Xunit;

namespace Modules.SampleOrders.Integration.Tests.ConsumerTests.Abstractions;

[CollectionDefinition("SampleOrdersConsumers")]
public sealed class ConsumerTestCollection
    : ICollectionFixture<ConsumerTestFixture>;
