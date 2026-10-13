using System.Security.Claims;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.BuildingBlocks.Presentation.Endpoints;
using OrderPro.BuildingBlocks.Presentation.Results;
using MediatR;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using OrderPro.Modules.Ordering.Application.Settlements;
using OrderPro.Modules.Ordering.Application.Settlements.Commands.SettleDeliveryRoute;

namespace OrderPro.Modules.Ordering.Presentation.Settlements;

internal sealed class SettleDeliveryRoute : IEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder app)
    {
        app.MapPost("ordering/admin/routing/routes/{id:guid}/settlement", async (
            Guid id,
            Request request,
            ClaimsPrincipal claims,
            ISender sender,
            CancellationToken cancellationToken) =>
        {
            if (!CurrentUser.TryGetTrustedId(claims, out Guid actorId))
            {
                return Results.Unauthorized();
            }

            Result<RouteSettlementResultResponse> result = await sender.Send(
                new SettleDeliveryRouteCommand(
                    id,
                    actorId,
                    request.RowVersion,
                    request.IdempotencyKey,
                    request.Outcomes ?? []),
                cancellationToken);
            return result.Match(Results.Ok, ApiResults.Problem);
        })
        .RequireAuthorization(Permissions.ManageSettlements)
        .HasApiVersion(ApiVersions.V1)
        .WithTags(Tags.Settlements);
    }

    internal sealed record Request(
        string RowVersion,
        string IdempotencyKey,
        IReadOnlyList<RouteSettlementOutcome>? Outcomes);
}
