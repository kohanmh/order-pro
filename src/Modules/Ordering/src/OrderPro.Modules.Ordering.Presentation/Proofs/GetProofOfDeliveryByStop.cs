using System.Security.Claims;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.BuildingBlocks.Presentation.Endpoints;
using MediatR;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using OrderPro.Modules.Ordering.Application.Abstractions.Proofs;
using OrderPro.Modules.Ordering.Application.Proofs.Queries.GetProofOfDeliveryByStop;

namespace OrderPro.Modules.Ordering.Presentation.Proofs;

internal sealed class GetProofOfDeliveryByStop : IEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder app)
    {
        app.MapGet("orders/proof-of-delivery/{stopId:guid}/{kind}", async (
            Guid stopId,
            string kind,
            ClaimsPrincipal claims,
            HttpContext httpContext,
            ISender sender,
            CancellationToken cancellationToken) =>
        {
            if (!CurrentUser.TryGetTrustedId(claims, out Guid userId))
            {
                return Results.Unauthorized();
            }

            Result<ProofDownload> result = await sender.Send(
                new GetProofOfDeliveryByStopQuery(stopId, kind, userId, CurrentUser.IsOrderingAdmin(claims)),
                cancellationToken);
            return ProofStreamResult.From(result, httpContext);
        })
        .RequireAuthorization(Permissions.GetOrders)
        .HasApiVersion(ApiVersions.V1)
        .WithTags(Tags.Proofs);
    }
}
