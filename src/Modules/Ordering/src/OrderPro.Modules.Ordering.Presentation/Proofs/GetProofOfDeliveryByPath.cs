using System.Security.Claims;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.BuildingBlocks.Presentation.Endpoints;
using MediatR;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using OrderPro.Modules.Ordering.Application.Abstractions.Proofs;
using OrderPro.Modules.Ordering.Application.Proofs.Queries.GetProofOfDeliveryByPath;

namespace OrderPro.Modules.Ordering.Presentation.Proofs;

internal sealed class GetProofOfDeliveryByPath : IEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder app)
    {
        app.MapGet("orders/proof-of-delivery/by-path/{**proofPath}", async (
            string proofPath,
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
                new GetProofOfDeliveryByPathQuery(proofPath, userId, CurrentUser.IsOrderingAdmin(claims)),
                cancellationToken);
            return ProofStreamResult.From(result, httpContext);
        })
        .RequireAuthorization(Permissions.GetOrders)
        .HasApiVersion(ApiVersions.V1)
        .WithTags(Tags.Proofs);
    }
}
