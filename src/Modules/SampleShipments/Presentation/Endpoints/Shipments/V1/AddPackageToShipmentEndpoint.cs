using Asp.Versioning;
using MediatR;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using Modules.SampleShipments.Application.Shipments.AddPackageToShipment;
using ModularTemplate.Presentation.Endpoints;
using ModularTemplate.Presentation.Results;

namespace Modules.SampleShipments.Presentation.Endpoints.Shipments.V1;

internal sealed class AddPackageToShipmentEndpoint : IEndpoint
{
    public void MapEndpoint(RouteGroupBuilder group)
    {
        group.MapPost("/{id:guid}/packages", AddPackageToShipmentAsync)
            .WithName("AddShipmentPackage")
            .WithSummary("Add a package to a shipment")
            .WithDescription("Adds a physical package (box) to an existing shipment.")
            .MapToApiVersion(new ApiVersion(1, 0))
            .Produces<ApiEnvelope<object>>(StatusCodes.Status200OK)
            .ProducesValidationProblem()
            .ProducesProblem(StatusCodes.Status404NotFound)
            .ProducesProblem(StatusCodes.Status409Conflict)
            .ProducesProblem(StatusCodes.Status500InternalServerError);
    }

    private static async Task<IResult> AddPackageToShipmentAsync(
        Guid id,
        AddPackageRequest request,
        ISender sender,
        CancellationToken cancellationToken)
    {
        var command = new AddPackageToShipmentCommand(
            id,
            request.TrackingNumber,
            request.WeightLbs,
            request.LengthIn,
            request.WidthIn,
            request.HeightIn,
            request.DeclaredValueUsd);

        var result = await sender.Send(command, cancellationToken);

        return result.Match(
            () => ApiResponse.Success(),
            ApiResponse.Problem);
    }
}

public sealed record AddPackageRequest(
    string TrackingNumber,
    decimal WeightLbs,
    decimal LengthIn,
    decimal WidthIn,
    decimal HeightIn,
    decimal? DeclaredValueUsd);
