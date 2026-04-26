using Bogus;
using MediatR;
using Microsoft.Extensions.DependencyInjection;
using Modules.SampleShipments.Application.Shipments.AddPackageToShipment;
using Modules.SampleShipments.Application.Shipments.CreateShipment;
using Modules.SampleShipments.Application.Shipments.UpdateShipmentStatus;
using Modules.SampleShipments.Domain.Shipments;
using Modules.SampleShipments.Integration.Tests.EventProducerTests.Abstractions;
using Modules.SampleShipments.IntegrationEvents;

namespace Modules.SampleShipments.Integration.Tests.EventProducerTests;

/// <summary>
/// Verifies that transitioning a shipment to InTransit causes ShipmentDispatchedIntegrationEvent
/// to be published via the outbox pipeline.
/// </summary>
public class ShipmentDispatchedEventTests(EventProducerTestFixture fixture)
    : EventProducerTestBase(fixture)
{
    private static readonly Faker Faker = new();

    [Fact]
    public async Task TransitionToInTransit_Publishes_ShipmentDispatchedIntegrationEvent()
    {
        // Arrange — create shipment
        using var scope = Fixture.Services.CreateScope();
        var sender = scope.ServiceProvider.GetRequiredService<ISender>();

        var createResult = await sender.Send(new CreateShipmentCommand(
            OrderId: EventProducerTestFixture.TestOrderId,
            Carrier: "FedEx",
            ServiceLevel: "Express",
            ShipToName: Faker.Name.FullName(),
            ShipToAddressLine1: Faker.Address.StreetAddress(),
            ShipToAddressLine2: null,
            ShipToCity: Faker.Address.City(),
            ShipToState: Faker.Address.StateAbbr(),
            ShipToPostalCode: Faker.Address.ZipCode(),
            ShipToCountry: "US",
            EstimatedDeliveryDate: null));

        Assert.True(createResult.IsSuccess, $"Create failed: {createResult.Error}");
        var shipmentId = createResult.Value;

        // Add package (required before ReadyForPickup)
        var addPkgResult = await sender.Send(new AddPackageToShipmentCommand(
            ShipmentId: shipmentId,
            TrackingNumber: "1Z999AA10123456784",
            WeightLbs: 5.0m,
            LengthIn: 12m,
            WidthIn: 8m,
            HeightIn: 4m,
            DeclaredValueUsd: null));

        Assert.True(addPkgResult.IsSuccess, $"AddPackage failed: {addPkgResult.Error}");

        // Transition to ReadyForPickup
        var readyResult = await sender.Send(new UpdateShipmentStatusCommand(
            Id: shipmentId,
            NewStatus: ShipmentStatus.ReadyForPickup,
            TrackingDescription: "Package picked up by carrier",
            OccurredAtUtc: null,
            EstimatedDeliveryDate: null));

        Assert.True(readyResult.IsSuccess, $"ReadyForPickup failed: {readyResult.Error}");

        // Flush outbox from create/package/ready phases so spy is clean before InTransit
        await Fixture.FlushOutboxAsync();
        Fixture.Spy.Clear();

        // Transition to InTransit — this is the event we're testing
        var inTransitResult = await sender.Send(new UpdateShipmentStatusCommand(
            Id: shipmentId,
            NewStatus: ShipmentStatus.InTransit,
            TrackingDescription: "Shipment departed facility",
            OccurredAtUtc: null,
            EstimatedDeliveryDate: DateTime.UtcNow.AddDays(3)));

        Assert.True(inTransitResult.IsSuccess, $"InTransit failed: {inTransitResult.Error}");

        // Act — flush outbox to trigger domain event handler → publish integration event
        await Fixture.FlushOutboxAsync();

        // Assert
        Assert.True(Fixture.Spy.HasEvent<ShipmentDispatchedIntegrationEvent>(),
            "Expected ShipmentDispatchedIntegrationEvent to be published");

        var evt = Fixture.Spy.GetSingle<ShipmentDispatchedIntegrationEvent>();
        Assert.Equal(shipmentId, evt.ShipmentId);
        Assert.Equal(EventProducerTestFixture.TestOrderId, evt.OrderId);
        Assert.Equal("FedEx", evt.Carrier);
        Assert.NotEmpty(evt.TrackingNumbers);
        Assert.Contains("1Z999AA10123456784", evt.TrackingNumbers);
        Assert.NotEqual(Guid.Empty, evt.Id);
    }

    [Fact]
    public async Task TransitionToInTransit_Does_Not_Publish_ShipmentDeliveredIntegrationEvent()
    {
        // Arrange — create and transition to InTransit
        using var scope = Fixture.Services.CreateScope();
        var sender = scope.ServiceProvider.GetRequiredService<ISender>();

        var createResult = await sender.Send(new CreateShipmentCommand(
            OrderId: EventProducerTestFixture.TestOrderId,
            Carrier: "UPS",
            ServiceLevel: "Ground",
            ShipToName: Faker.Name.FullName(),
            ShipToAddressLine1: Faker.Address.StreetAddress(),
            ShipToAddressLine2: null,
            ShipToCity: Faker.Address.City(),
            ShipToState: Faker.Address.StateAbbr(),
            ShipToPostalCode: Faker.Address.ZipCode(),
            ShipToCountry: "US",
            EstimatedDeliveryDate: null));

        Assert.True(createResult.IsSuccess);
        var shipmentId = createResult.Value;

        await sender.Send(new AddPackageToShipmentCommand(
            ShipmentId: shipmentId,
            TrackingNumber: "UPSTRK0001",
            WeightLbs: 2.0m,
            LengthIn: 6m,
            WidthIn: 6m,
            HeightIn: 3m,
            DeclaredValueUsd: null));

        await sender.Send(new UpdateShipmentStatusCommand(
            Id: shipmentId,
            NewStatus: ShipmentStatus.ReadyForPickup,
            TrackingDescription: null,
            OccurredAtUtc: null,
            EstimatedDeliveryDate: null));

        await Fixture.FlushOutboxAsync();
        Fixture.Spy.Clear();

        await sender.Send(new UpdateShipmentStatusCommand(
            Id: shipmentId,
            NewStatus: ShipmentStatus.InTransit,
            TrackingDescription: null,
            OccurredAtUtc: null,
            EstimatedDeliveryDate: null));

        // Act
        await Fixture.FlushOutboxAsync();

        // Assert — only ShipmentDispatched, NOT ShipmentDelivered
        Assert.True(Fixture.Spy.HasEvent<ShipmentDispatchedIntegrationEvent>());
        Assert.False(Fixture.Spy.HasEvent<ShipmentDeliveredIntegrationEvent>());
    }
}
