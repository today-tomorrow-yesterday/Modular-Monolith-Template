using System.Net;
using System.Net.Http.Json;
using Bogus;
using Dapper;
using ModularTemplate.Presentation.Results;
using Modules.SampleShipments.Integration.Tests.EndpointTests.Abstractions;
using Modules.SampleShipments.Integration.Tests.Shared;
using Modules.SampleShipments.Presentation.Endpoints.Shipments.V1;
using Npgsql;

namespace Modules.SampleShipments.Integration.Tests.EndpointTests.Shipments;

public class CreateShipmentTests(SampleShipmentsEndpointTestFixture fixture)
    : SampleShipmentsEndpointTestBase(fixture)
{
    private static readonly Faker Faker = new();
    private readonly List<Guid> _createdShipmentIds = [];

    protected override async Task CleanupTestDataAsync()
    {
        if (_createdShipmentIds.Count == 0) return;

        await using var connection = new NpgsqlConnection(Fixture.ResolvedConnectionString);
        await connection.OpenAsync();
        // DELETE cascades to shipment_packages and tracking_events
        await connection.ExecuteAsync(
            "DELETE FROM shipments.shipments WHERE id = ANY(@ids)",
            new { ids = _createdShipmentIds.ToArray() });
    }

    [Fact]
    public async Task Should_CreateShipment_And_ReturnCreated()
    {
        // Arrange
        var request = BuildRequest();

        // Act
        var response = await Client.PostAsJsonAsync("/api/v1/shipments", request);

        // Assert
        await HttpAssert.IsCreatedAsync(response);

        var body = await response.Content.ReadFromJsonAsync<ApiEnvelope<CreateShipmentResponse>>();
        Assert.NotNull(body);
        Assert.True(body.IsSuccess);
        Assert.NotNull(body.Data);
        Assert.NotEqual(Guid.Empty, body.Data.Id);

        _createdShipmentIds.Add(body.Data.Id);
    }

    [Fact]
    public async Task Should_ReturnNotFound_WhenOrderNotInCache()
    {
        // Arrange — use an order ID that does not exist in cache
        var request = BuildRequest(orderId: Guid.CreateVersion7());

        // Act
        var response = await Client.PostAsJsonAsync("/api/v1/shipments", request);

        // Assert
        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
    }

    [Fact]
    public async Task Should_ReturnConflict_WhenActiveShipmentAlreadyExists()
    {
        // Arrange — create first shipment
        var request = BuildRequest();
        var firstResponse = await Client.PostAsJsonAsync("/api/v1/shipments", request);
        await HttpAssert.IsCreatedAsync(firstResponse);

        var firstBody = await firstResponse.Content.ReadFromJsonAsync<ApiEnvelope<CreateShipmentResponse>>();
        _createdShipmentIds.Add(firstBody!.Data!.Id);

        // Act — attempt to create second shipment for same order
        var response = await Client.PostAsJsonAsync("/api/v1/shipments", request);

        // Assert
        Assert.Equal(HttpStatusCode.Conflict, response.StatusCode);
    }

    [Fact]
    public async Task Should_ReturnBadRequest_WhenCarrierIsMissing()
    {
        // Arrange
        var request = BuildRequest() with { Carrier = string.Empty };

        // Act
        var response = await Client.PostAsJsonAsync("/api/v1/shipments", request);

        // Assert
        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    private static CreateShipmentRequest BuildRequest(Guid? orderId = null) => new(
        OrderId: orderId ?? SampleShipmentsEndpointTestFixture.TestOrderId,
        Carrier: "UPS",
        ServiceLevel: "Ground",
        ShipToName: Faker.Name.FullName(),
        ShipToAddressLine1: Faker.Address.StreetAddress(),
        ShipToAddressLine2: null,
        ShipToCity: Faker.Address.City(),
        ShipToState: Faker.Address.StateAbbr(),
        ShipToPostalCode: Faker.Address.ZipCode(),
        ShipToCountry: "US",
        EstimatedDeliveryDate: null);
}
