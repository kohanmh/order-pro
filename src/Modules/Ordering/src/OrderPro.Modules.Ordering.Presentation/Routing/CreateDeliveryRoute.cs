using OrderPro.BuildingBlocks.Domain;
using OrderPro.BuildingBlocks.Presentation.Endpoints;
using OrderPro.BuildingBlocks.Presentation.Results;
using MediatR;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using OrderPro.Modules.Ordering.Application.Routing;
using OrderPro.Modules.Ordering.Application.Routing.Commands.CreateDeliveryRoute;

namespace OrderPro.Modules.Ordering.Presentation.Routing;

internal sealed class CreateDeliveryRoute : IEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder app)
    {
        app.MapPost("ordering/admin/routing/routes", async (
            Request request,
            ISender sender,
            CancellationToken cancellationToken) =>
        {
            Result<DeliveryRouteResponse> result = await sender.Send(
                new CreateDeliveryRouteCommand(
                    request.RouteNumber,
                    request.VendorBranchId,
                    request.ServiceDate,
                    request.DriverId,
                    request.VehicleNumber,
                    request.Stops ?? [],
                    request.IdempotencyKey),
                cancellationToken);
            return result.Match(Results.Ok, ApiResults.Problem);
        })
        .RequireAuthorization(Permissions.ManageRoutes)
        .HasApiVersion(ApiVersions.V1)
        .WithTags(Tags.Routing);
    }

    internal sealed record Request(
        string RouteNumber,
        Guid VendorBranchId,
        DateOnly ServiceDate,
        Guid DriverId,
        string VehicleNumber,
        IReadOnlyList<RouteStopRequest>? Stops,
        string IdempotencyKey);
}
