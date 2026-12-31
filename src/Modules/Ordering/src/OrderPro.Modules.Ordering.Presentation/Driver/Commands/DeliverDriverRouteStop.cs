using System.Security.Claims;
using OrderPro.Modules.Ordering.Application.Routing;
using OrderPro.Modules.Ordering.Application.Routing.Commands.CompleteDriverRouteStop;

namespace OrderPro.Modules.Ordering.Presentation.Driver;

internal sealed class DeliverDriverRouteStop : IEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder app)
    {
        app.MapPost("driver/routes/stops/{stopId:guid}/deliver", async (
            Guid stopId,
            DriverStopOutcomeRequest request,
            ClaimsPrincipal claims,
            ISender sender,
            CancellationToken cancellationToken) =>
        {
            if (!CurrentUser.TryGetTrustedId(claims, out Guid driverId))
            {
                return Results.Unauthorized();
            }

            Result<RouteStopResponse> result = await sender.Send(
                new CompleteDriverRouteStopCommand(
                    stopId,
                    driverId,
                    "deliver",
                    request.ProofSignatureObjectKey,
                    request.ProofPhotoObjectKey,
                    request.Latitude,
                    request.Longitude,
                    request.FailureReason,
                    request.RowVersion,
                    request.IdempotencyKey,
                    request.RecipientName,
                    request.RecipientPhone),
                cancellationToken);
            return result.Match(Results.Ok, ApiResults.Problem);
        })
        .RequireAuthorization(Permissions.DriverRoutes)
        .HasApiVersion(ApiVersions.V1)
        .WithTags(Tags.Driver);
    }
}
