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
/// Verifies that transitioning a shipment to Delivered causes ShipmentDeliveredIntegrationEvent
/// to be published via the outbox pipeline.
/// </summary>
public class ShipmentDeliveredEventTests(EventProducerTestFixture fixture)
    : EventProducerTestBase(fixture)
{
    private static readonly Faker Faker = new();

    [Fact]
    public async Task TransitionToDelivered_Publishes_ShipmentDeliveredIntegrationEvent()
    {
        // Arrange — create shipment and advance through InTransit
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

        await sender.Send(new AddPackageToShipmentCommand(
            ShipmentId: shipmentId,
            TrackingNumber: "FEDEX001DELIVER",
            WeightLbs: 3.0m,
            LengthIn: 10m,
            WidthIn: 8m,
            HeightIn: 5m,
            DeclaredValueUsd: null));

        await sender.Send(new UpdateShipmentStatusCommand(
            Id: shipmentId,
            NewStatus: ShipmentStatus.ReadyForPickup,
            TrackingDescription: null,
            OccurredAtUtc: null,
            EstimatedDeliveryDate: null));

        await sender.Send(new UpdateShipmentStatusCommand(
            Id: shipmentId,
            NewStatus: ShipmentStatus.InTransit,
            TrackingDescription: "In transit",
            OccurredAtUtc: null,
            EstimatedDeliveryDate: DateTime.UtcNow.AddDays(1)));

        await sender.Send(new UpdateShipmentStatusCommand(
            Id: shipmentId,
            NewStatus: ShipmentStatus.OutForDelivery,
            TrackingDescription: "Out for delivery",
            OccurredAtUtc: null,
            EstimatedDeliveryDate: null));

        // Flush all events from earlier transitions so spy is clean
        await Fixture.FlushOutboxAsync();
        Fixture.Spy.Clear();

        // Act — transition to Delivered
        var deliveredResult = await sender.Send(new UpdateShipmentStatusCommand(
            Id: shipmentId,
            NewStatus: ShipmentStatus.Delivered,
            TrackingDescription: "Package delivered",
            OccurredAtUtc: null,
            EstimatedDeliveryDate: null));

        Assert.True(deliveredResult.IsSuccess, $"Delivered transition failed: {deliveredResult.Error}");

        await Fixture.FlushOutboxAsync();

        // Assert
        Assert.True(Fixture.Spy.HasEvent<ShipmentDeliveredIntegrationEvent>(),
            "Expected ShipmentDeliveredIntegrationEvent to be published");

        var evt = Fixture.Spy.GetSingle<ShipmentDeliveredIntegrationEvent>();
        Assert.Equal(shipmentId, evt.ShipmentId);
        Assert.Equal(EventProducerTestFixture.TestOrderId, evt.OrderId);
        Assert.NotEqual(Guid.Empty, evt.Id);
    }

    [Fact]
    public async Task TransitionToDelivered_Does_Not_Publish_ShipmentDispatchedIntegrationEvent()
    {
        // Arrange — advance to InTransit first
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

        var shipmentId = createResult.Value;

        await sender.Send(new AddPackageToShipmentCommand(
            ShipmentId: shipmentId,
            TrackingNumber: "UPSDLV001",
            WeightLbs: 1.5m,
            LengthIn: 6m,
            WidthIn: 6m,
            HeightIn: 4m,
            DeclaredValueUsd: null));

        await sender.Send(new UpdateShipmentStatusCommand(
            Id: shipmentId,
            NewStatus: ShipmentStatus.ReadyForPickup,
            TrackingDescription: null,
            OccurredAtUtc: null,
            EstimatedDeliveryDate: null));

        await sender.Send(new UpdateShipmentStatusCommand(
            Id: shipmentId,
            NewStatus: ShipmentStatus.InTransit,
            TrackingDescription: null,
            OccurredAtUtc: null,
            EstimatedDeliveryDate: null));

        await sender.Send(new UpdateShipmentStatusCommand(
            Id: shipmentId,
            NewStatus: ShipmentStatus.OutForDelivery,
            TrackingDescription: null,
            OccurredAtUtc: null,
            EstimatedDeliveryDate: null));

        await Fixture.FlushOutboxAsync();
        Fixture.Spy.Clear();

        // Act — deliver
        await sender.Send(new UpdateShipmentStatusCommand(
            Id: shipmentId,
            NewStatus: ShipmentStatus.Delivered,
            TrackingDescription: null,
            OccurredAtUtc: null,
            EstimatedDeliveryDate: null));

        await Fixture.FlushOutboxAsync();

        // Assert — only ShipmentDelivered, NOT ShipmentDispatched again
        Assert.True(Fixture.Spy.HasEvent<ShipmentDeliveredIntegrationEvent>());
        Assert.False(Fixture.Spy.HasEvent<ShipmentDispatchedIntegrationEvent>());
    }
}
