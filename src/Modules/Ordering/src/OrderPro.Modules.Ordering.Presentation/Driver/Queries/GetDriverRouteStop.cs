using System.Security.Claims;
using OrderPro.Modules.Ordering.Application.Routing;
using OrderPro.Modules.Ordering.Application.Routing.Queries.GetDriverRouteStop;

namespace OrderPro.Modules.Ordering.Presentation.Driver;

internal sealed class GetDriverRouteStop : IEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder app)
    {
        app.MapGet("driver/routes/stops/{stopId:guid}", async (
            Guid stopId,
            ClaimsPrincipal claims,
            ISender sender,
            CancellationToken cancellationToken) =>
        {
            if (!CurrentUser.TryGetTrustedId(claims, out Guid driverId))
            {
                return Results.Unauthorized();
            }

            Result<RouteStopResponse> result =
                await sender.Send(new GetDriverRouteStopQuery(driverId, stopId), cancellationToken);
            return result.Match(Results.Ok, ApiResults.Problem);
        })
        .RequireAuthorization(Permissions.DriverRoutes)
        .Produces<Result<RouteStopResponse>>(StatusCodes.Status200OK, "application/json")
        .HasApiVersion(ApiVersions.V1)
        .WithTags(Tags.Driver);
    }
}
