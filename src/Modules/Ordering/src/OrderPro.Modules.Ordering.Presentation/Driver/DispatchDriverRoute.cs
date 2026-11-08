using System.Security.Claims;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.BuildingBlocks.Presentation.Endpoints;
using OrderPro.BuildingBlocks.Presentation.Results;
using MediatR;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using OrderPro.Modules.Ordering.Application.Routing;
using OrderPro.Modules.Ordering.Application.Routing.Commands.DispatchDriverRoute;

namespace OrderPro.Modules.Ordering.Presentation.Driver;

internal sealed class DispatchDriverRoute : IEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder app)
    {
        app.MapPost("driver/routes/{id:guid}/dispatch", async (
            Guid id,
            Request request,
            ClaimsPrincipal claims,
            ISender sender,
            CancellationToken cancellationToken) =>
        {
            if (!CurrentUser.TryGetTrustedId(claims, out Guid driverId))
            {
                return Results.Unauthorized();
            }

            Result<DeliveryRouteResponse> result = await sender.Send(
                new DispatchDriverRouteCommand(id, driverId, request.RowVersion, request.IdempotencyKey),
                cancellationToken);
            return result.Match(Results.Ok, ApiResults.Problem);
        })
        .RequireAuthorization(Permissions.DriverRoutes)
        .HasApiVersion(ApiVersions.V1)
        .WithTags(Tags.Driver);
    }

    internal sealed record Request(string RowVersion, string IdempotencyKey);
}
