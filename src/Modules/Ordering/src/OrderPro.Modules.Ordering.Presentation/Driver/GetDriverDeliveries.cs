using System.Security.Claims;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.BuildingBlocks.Presentation.Endpoints;
using OrderPro.BuildingBlocks.Presentation.Results;
using MediatR;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using OrderPro.Modules.Ordering.Application.Deliveries;
using OrderPro.Modules.Ordering.Application.Deliveries.Queries.GetDriverDeliveries;

namespace OrderPro.Modules.Ordering.Presentation.Driver;

internal sealed class GetDriverDeliveries : IEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder app)
    {
        app.MapGet("driver/deliveries", async (
            ClaimsPrincipal claims,
            ISender sender,
            CancellationToken cancellationToken) =>
        {
            if (!CurrentUser.TryGetTrustedId(claims, out Guid driverId))
            {
                return Results.Unauthorized();
            }

            Result<IReadOnlyList<DeliveryAssignmentResponse>> result =
                await sender.Send(new GetDriverDeliveriesQuery(driverId), cancellationToken);
            return result.Match(Results.Ok, ApiResults.Problem);
        })
        .RequireAuthorization(Permissions.DriverRoutes)
        .Produces<Result<IReadOnlyList<DeliveryAssignmentResponse>>>(StatusCodes.Status200OK, "application/json")
        .HasApiVersion(ApiVersions.V1)
        .WithTags(Tags.Driver);
    }
}
