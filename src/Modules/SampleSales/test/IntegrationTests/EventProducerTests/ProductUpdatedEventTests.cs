using MediatR;
using Microsoft.Extensions.DependencyInjection;
using Modules.SampleSales.Application.Products.CreateProduct;
using Modules.SampleSales.Application.Products.UpdateProduct;
using Modules.SampleSales.IntegrationTests.EventProducerTests.Abstractions;
using Modules.SampleSales.IntegrationEvents;

namespace Modules.SampleSales.IntegrationTests.EventProducerTests;

/// <summary>
/// Verifies that updating a product causes ProductUpdatedIntegrationEvent
/// to be published via the outbox pipeline.
/// </summary>
public class ProductUpdatedEventTests(EventProducerTestFixture fixture)
    : EventProducerTestBase(fixture)
{
    [Fact]
    public async Task UpdateProduct_Publishes_ProductUpdatedIntegrationEvent()
    {
        // Arrange — create a product first
        using var scope = Fixture.Services.CreateScope();
        var sender = scope.ServiceProvider.GetRequiredService<ISender>();

        var createResult = await sender.Send(new CreateProductCommand(
            Name: "Original Name",
            Description: "Original description",
            Price: 50.00m,
            InternalCost: null));

        Assert.True(createResult.IsSuccess);
        var productId = createResult.Value;

        // Flush and clear the ProductCreated event so spy is clean
        await Fixture.FlushOutboxAsync();
        Fixture.Spy.Clear();

        // Act — update the product
        var updateResult = await sender.Send(new UpdateProductCommand(
            ProductId: productId,
            Name: "Updated Name",
            Description: "Updated description",
            Price: 75.00m,
            IsActive: true));

        Assert.True(updateResult.IsSuccess, $"UpdateProduct failed: {updateResult.Error}");

        await Fixture.FlushOutboxAsync();

        // Assert
        Assert.True(Fixture.Spy.HasEvent<ProductUpdatedIntegrationEvent>(),
            "Expected ProductUpdatedIntegrationEvent to be published");

        var evt = Fixture.Spy.GetSingle<ProductUpdatedIntegrationEvent>();
        Assert.Equal(productId, evt.ProductId);
        Assert.Equal("Updated Name", evt.Name);
        Assert.Equal("Updated description", evt.Description);
        Assert.Equal(75.00m, evt.Price);
        Assert.True(evt.IsActive);
        Assert.NotEqual(Guid.Empty, evt.Id);
    }

    [Fact]
    public async Task DeactivateProduct_Publishes_ProductUpdatedIntegrationEvent_WithIsActiveFalse()
    {
        // Arrange
        using var scope = Fixture.Services.CreateScope();
        var sender = scope.ServiceProvider.GetRequiredService<ISender>();

        var createResult = await sender.Send(new CreateProductCommand(
            Name: "Active Widget",
            Description: null,
            Price: 30.00m,
            InternalCost: null));

        var productId = createResult.Value;
        await Fixture.FlushOutboxAsync();
        Fixture.Spy.Clear();

        // Act — deactivate
        await sender.Send(new UpdateProductCommand(
            ProductId: productId,
            Name: "Active Widget",
            Description: null,
            Price: 30.00m,
            IsActive: false));

        await Fixture.FlushOutboxAsync();

        // Assert
        var evt = Fixture.Spy.GetSingle<ProductUpdatedIntegrationEvent>();
        Assert.Equal(productId, evt.ProductId);
        Assert.False(evt.IsActive);
    }

    [Fact]
    public async Task UpdateProduct_Does_Not_Publish_ProductCreatedIntegrationEvent()
    {
        // Arrange
        using var scope = Fixture.Services.CreateScope();
        var sender = scope.ServiceProvider.GetRequiredService<ISender>();

        var createResult = await sender.Send(new CreateProductCommand(
            Name: "Widget X",
            Description: null,
            Price: 10.00m,
            InternalCost: null));

        await Fixture.FlushOutboxAsync();
        Fixture.Spy.Clear();

        // Act
        await sender.Send(new UpdateProductCommand(
            ProductId: createResult.Value,
            Name: "Widget X v2",
            Description: null,
            Price: 12.00m,
            IsActive: true));

        await Fixture.FlushOutboxAsync();

        // Assert — update raises ProductUpdated, NOT ProductCreated
        Assert.True(Fixture.Spy.HasEvent<ProductUpdatedIntegrationEvent>());
        Assert.False(Fixture.Spy.HasEvent<ProductCreatedIntegrationEvent>());
    }
}
