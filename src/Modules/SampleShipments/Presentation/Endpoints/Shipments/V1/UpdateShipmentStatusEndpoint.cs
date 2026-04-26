using Asp.Versioning;
using MediatR;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using Modules.SampleShipments.Application.Shipments.UpdateShipmentStatus;
using Modules.SampleShipments.Domain.Shipments;
using ModularTemplate.Presentation.Endpoints;
using ModularTemplate.Presentation.Results;

namespace Modules.SampleShipments.Presentation.Endpoints.Shipments.V1;

internal sealed class UpdateShipmentStatusEndpoint : IEndpoint
{
    public void MapEndpoint(RouteGroupBuilder group)
    {
        group.MapPut("/{id:guid}/status", UpdateShipmentStatusAsync)
            .WithName("UpdateShipmentStatus")
            .WithSummary("Update shipment status")
            .WithDescription("Advances the shipment to a new status.")
            .MapToApiVersion(new ApiVersion(1, 0))
            .Produces<ApiEnvelope<object>>(StatusCodes.Status200OK)
            .ProducesValidationProblem()
            .ProducesProblem(StatusCodes.Status404NotFound)
            .ProducesProblem(StatusCodes.Status409Conflict)
            .ProducesProblem(StatusCodes.Status500InternalServerError);
    }

    private static async Task<IResult> UpdateShipmentStatusAsync(
        Guid id,
        UpdateShipmentStatusRequest request,
        ISender sender,
        CancellationToken cancellationToken)
    {
        var command = new UpdateShipmentStatusCommand(
            id,
            request.NewStatus,
            request.TrackingDescription,
            request.OccurredAtUtc,
            request.EstimatedDeliveryDate);

        var result = await sender.Send(command, cancellationToken);

        return result.Match(
            () => ApiResponse.Success(),
            ApiResponse.Problem);
    }
}

public sealed record UpdateShipmentStatusRequest(
    ShipmentStatus NewStatus,
    string? TrackingDescription,
    DateTime? OccurredAtUtc,
    DateTime? EstimatedDeliveryDate);
