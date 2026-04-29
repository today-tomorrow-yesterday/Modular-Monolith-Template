using MediatR;
using Microsoft.Extensions.DependencyInjection;
using Modules.SampleSales.Application.Products.CreateProduct;
using Modules.SampleSales.IntegrationTests.EventProducerTests.Abstractions;
using Modules.SampleSales.IntegrationEvents;

namespace Modules.SampleSales.IntegrationTests.EventProducerTests;

/// <summary>
/// Verifies that creating a product causes ProductCreatedIntegrationEvent
/// to be published via the outbox pipeline.
/// </summary>
public class ProductCreatedEventTests(EventProducerTestFixture fixture)
    : EventProducerTestBase(fixture)
{
    [Fact]
    public async Task CreateProduct_Publishes_ProductCreatedIntegrationEvent()
    {
        // Arrange
        using var scope = Fixture.Services.CreateScope();
        var sender = scope.ServiceProvider.GetRequiredService<ISender>();

        var createResult = await sender.Send(new CreateProductCommand(
            Name: "Premium Widget",
            Description: "A high-quality widget for testing",
            Price: 99.99m,
            InternalCost: 45.00m));

        Assert.True(createResult.IsSuccess, $"CreateProduct failed: {createResult.Error}");
        var productId = createResult.Value;

        // Act — flush outbox to trigger domain event handler → publish integration event
        await Fixture.FlushOutboxAsync();

        // Assert
        Assert.True(Fixture.Spy.HasEvent<ProductCreatedIntegrationEvent>(),
            "Expected ProductCreatedIntegrationEvent to be published");

        var evt = Fixture.Spy.GetSingle<ProductCreatedIntegrationEvent>();
        Assert.Equal(productId, evt.ProductId);
        Assert.Equal("Premium Widget", evt.Name);
        Assert.Equal("A high-quality widget for testing", evt.Description);
        Assert.Equal(99.99m, evt.Price);
        Assert.NotEqual(Guid.Empty, evt.Id);
    }

    [Fact]
    public async Task CreateProduct_Does_Not_Publish_ProductUpdatedIntegrationEvent()
    {
        // Arrange
        using var scope = Fixture.Services.CreateScope();
        var sender = scope.ServiceProvider.GetRequiredService<ISender>();

        await sender.Send(new CreateProductCommand(
            Name: "Basic Widget",
            Description: null,
            Price: 19.99m,
            InternalCost: null));

        // Act
        await Fixture.FlushOutboxAsync();

        // Assert — create raises ProductCreated, NOT ProductUpdated
        Assert.True(Fixture.Spy.HasEvent<ProductCreatedIntegrationEvent>());
        Assert.False(Fixture.Spy.HasEvent<ProductUpdatedIntegrationEvent>());
    }

    [Fact]
    public async Task CreateProduct_WithoutDescription_Publishes_NullDescription()
    {
        // Arrange
        using var scope = Fixture.Services.CreateScope();
        var sender = scope.ServiceProvider.GetRequiredService<ISender>();

        await sender.Send(new CreateProductCommand(
            Name: "No-Description Widget",
            Description: null,
            Price: 5.00m,
            InternalCost: null));

        // Act
        await Fixture.FlushOutboxAsync();

        // Assert
        var evt = Fixture.Spy.GetSingle<ProductCreatedIntegrationEvent>();
        Assert.Null(evt.Description);
    }
}
