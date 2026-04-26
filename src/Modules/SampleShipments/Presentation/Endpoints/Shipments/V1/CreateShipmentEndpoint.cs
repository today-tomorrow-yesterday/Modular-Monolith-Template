using Asp.Versioning;
using MediatR;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using Modules.SampleShipments.Application.Shipments.CreateShipment;
using ModularTemplate.Presentation.Endpoints;
using ModularTemplate.Presentation.Results;

namespace Modules.SampleShipments.Presentation.Endpoints.Shipments.V1;

internal sealed class CreateShipmentEndpoint : IEndpoint
{
    public void MapEndpoint(RouteGroupBuilder group)
    {
        group.MapPost("/", CreateShipmentAsync)
            .WithName("CreateShipment")
            .WithSummary("Create a new shipment")
            .WithDescription("Creates a new shipment for an order. The order must exist in the local cache.")
            .MapToApiVersion(new ApiVersion(1, 0))
            .Produces<ApiEnvelope<CreateShipmentResponse>>(StatusCodes.Status201Created)
            .ProducesValidationProblem()
            .ProducesProblem(StatusCodes.Status404NotFound)
            .ProducesProblem(StatusCodes.Status409Conflict)
            .ProducesProblem(StatusCodes.Status500InternalServerError);
    }

    private static async Task<IResult> CreateShipmentAsync(
        CreateShipmentRequest request,
        ISender sender,
        CancellationToken cancellationToken)
    {
        var command = new CreateShipmentCommand(
            request.OrderId,
            request.Carrier,
            request.ServiceLevel,
            request.ShipToName,
            request.ShipToAddressLine1,
            request.ShipToAddressLine2,
            request.ShipToCity,
            request.ShipToState,
            request.ShipToPostalCode,
            request.ShipToCountry ?? "US",
            request.EstimatedDeliveryDate);

        var result = await sender.Send(command, cancellationToken);

        return result.Match(
            id => ApiResponse.Created($"/shipments/{id}", new CreateShipmentResponse(id)),
            ApiResponse.Problem);
    }
}

public sealed record CreateShipmentRequest(
    Guid OrderId,
    string Carrier,
    string ServiceLevel,
    string ShipToName,
    string ShipToAddressLine1,
    string? ShipToAddressLine2,
    string ShipToCity,
    string ShipToState,
    string ShipToPostalCode,
    string? ShipToCountry,
    DateTime? EstimatedDeliveryDate);

public sealed record CreateShipmentResponse(Guid Id);
