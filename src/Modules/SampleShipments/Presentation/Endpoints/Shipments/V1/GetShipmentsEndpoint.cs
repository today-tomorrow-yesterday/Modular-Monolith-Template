using Asp.Versioning;
using MediatR;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using Modules.SampleShipments.Application.Shipments.GetShipments;
using Modules.SampleShipments.Domain.Shipments;
using ModularTemplate.Presentation.Endpoints;
using ModularTemplate.Presentation.Results;

namespace Modules.SampleShipments.Presentation.Endpoints.Shipments.V1;

internal sealed class GetShipmentsEndpoint : IEndpoint
{
    public void MapEndpoint(RouteGroupBuilder group)
    {
        group.MapGet("/", GetShipmentsAsync)
            .WithName("GetAllShipments")
            .WithSummary("List shipments")
            .WithDescription("Returns a list of shipment summaries. Supports filtering by order ID or status.")
            .MapToApiVersion(new ApiVersion(1, 0))
            .Produces<ApiEnvelope<IReadOnlyCollection<ShipmentSummaryResponse>>>(StatusCodes.Status200OK)
            .ProducesProblem(StatusCodes.Status500InternalServerError);
    }

    private static async Task<IResult> GetShipmentsAsync(
        Guid? orderId,
        ShipmentStatus? status,
        ISender sender,
        CancellationToken cancellationToken)
    {
        var query = new GetShipmentsQuery(orderId, status);
        var result = await sender.Send(query, cancellationToken);
        return result.Match(ApiResponse.Ok, ApiResponse.Problem);
    }
}
