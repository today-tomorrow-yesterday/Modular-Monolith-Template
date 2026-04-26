using System.Net;
using System.Net.Http.Json;
using Bogus;
using Dapper;
using MediatR;
using Microsoft.Extensions.DependencyInjection;
using ModularTemplate.Presentation.Results;
using Modules.SampleShipments.Application.Shipments.CreateShipment;
using Modules.SampleShipments.Application.Shipments.GetShipment;
using Modules.SampleShipments.Integration.Tests.EndpointTests.Abstractions;
using Modules.SampleShipments.Integration.Tests.Shared;
using Npgsql;

namespace Modules.SampleShipments.Integration.Tests.EndpointTests.Shipments;

public class GetShipmentTests(SampleShipmentsEndpointTestFixture fixture)
    : SampleShipmentsEndpointTestBase(fixture)
{
    private static readonly Faker Faker = new();
    private readonly List<Guid> _createdShipmentIds = [];

    protected override async Task CleanupTestDataAsync()
    {
        if (_createdShipmentIds.Count == 0) return;

        await using var connection = new NpgsqlConnection(Fixture.ResolvedConnectionString);
        await connection.OpenAsync();
        await connection.ExecuteAsync(
            "DELETE FROM shipments.shipments WHERE id = ANY(@ids)",
            new { ids = _createdShipmentIds.ToArray() });
    }

    [Fact]
    public async Task Should_ReturnShipment_WhenShipmentExists()
    {
        // Arrange — create shipment via command
        using var scope = Fixture.Services.CreateScope();
        var sender = scope.ServiceProvider.GetRequiredService<ISender>();
        var result = await sender.Send(BuildCreateCommand());

        Assert.True(result.IsSuccess);
        var shipmentId = result.Value;
        _createdShipmentIds.Add(shipmentId);

        // Act
        var response = await Client.GetAsync($"/api/v1/shipments/{shipmentId}");

        // Assert
        await HttpAssert.IsOkAsync(response);

        var body = await response.Content.ReadFromJsonAsync<ApiEnvelope<ShipmentResponse>>();
        Assert.NotNull(body);
        Assert.True(body.IsSuccess);
        Assert.NotNull(body.Data);
        Assert.Equal(shipmentId, body.Data.Id);
        Assert.Equal(SampleShipmentsEndpointTestFixture.TestOrderId, body.Data.OrderId);
        Assert.Equal("UPS", body.Data.Carrier);
        Assert.Equal("Ground", body.Data.ServiceLevel);
        Assert.Empty(body.Data.Packages);
    }

    [Fact]
    public async Task Should_ReturnNotFound_WhenShipmentDoesNotExist()
    {
        // Act
        var response = await Client.GetAsync($"/api/v1/shipments/{Guid.CreateVersion7()}");

        // Assert
        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
    }

    private static CreateShipmentCommand BuildCreateCommand() => new(
        OrderId: SampleShipmentsEndpointTestFixture.TestOrderId,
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
