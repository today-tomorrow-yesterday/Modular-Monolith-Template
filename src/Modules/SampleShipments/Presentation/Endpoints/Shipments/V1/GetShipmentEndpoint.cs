using Asp.Versioning;
using MediatR;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using Modules.SampleShipments.Application.Shipments.GetShipment;
using ModularTemplate.Presentation.Endpoints;
using ModularTemplate.Presentation.Results;

namespace Modules.SampleShipments.Presentation.Endpoints.Shipments.V1;

internal sealed class GetShipmentEndpoint : IEndpoint
{
    public void MapEndpoint(RouteGroupBuilder group)
    {
        group.MapGet("/{id:guid}", GetShipmentByIdAsync)
            .WithName("GetShipmentById")
            .WithSummary("Get a shipment by ID")
            .WithDescription("Returns full shipment details including all packages and their tracking event history.")
            .MapToApiVersion(new ApiVersion(1, 0))
            .Produces<ApiEnvelope<ShipmentResponse>>(StatusCodes.Status200OK)
            .ProducesProblem(StatusCodes.Status404NotFound)
            .ProducesProblem(StatusCodes.Status500InternalServerError);
    }

    private static async Task<IResult> GetShipmentByIdAsync(
        Guid id,
        ISender sender,
        CancellationToken cancellationToken)
    {
        var query = new GetShipmentQuery(id);
        var result = await sender.Send(query, cancellationToken);
        return result.Match(ApiResponse.Ok, ApiResponse.Problem);
    }
}
