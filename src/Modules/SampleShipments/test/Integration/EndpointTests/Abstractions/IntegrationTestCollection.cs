using Xunit;

namespace Modules.SampleShipments.Integration.Tests.EndpointTests.Abstractions;

[CollectionDefinition("SampleShipmentsEndpoint")]
public sealed class SampleShipmentsEndpointTestCollection
    : ICollectionFixture<SampleShipmentsEndpointTestFixture>;
