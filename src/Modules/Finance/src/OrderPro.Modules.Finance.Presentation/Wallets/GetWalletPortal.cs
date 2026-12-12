using System.Security.Claims;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.BuildingBlocks.Presentation.Endpoints;
using OrderPro.BuildingBlocks.Presentation.Results;
using MediatR;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using OrderPro.Modules.Finance.Application.Wallets;
using OrderPro.Modules.Finance.Application.Wallets.Queries.GetWalletPortal;

namespace OrderPro.Modules.Finance.Presentation.Wallets;

internal sealed class GetWalletPortal : IEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder app)
    {
        app.MapGet("finance/wallet", async (
            Guid customerId,
            ClaimsPrincipal claims,
            ISender sender,
            CancellationToken cancellationToken) =>
        {
            if (!CurrentUser.TryGetId(claims, out Guid actorId))
            {
                return Results.Unauthorized();
            }

            bool customerAdmin = CurrentUser.IsCustomerAdmin(claims);
            Result<WalletPortalResponse> result = await sender.Send(
                new GetWalletPortalQuery(customerId, actorId, customerAdmin),
                cancellationToken);
            return result.Match(Results.Ok, ApiResults.Problem);
        })
        .RequireAuthorization(Permissions.CustomerFinanceRead)
        .Produces<Result<WalletPortalResponse>>(StatusCodes.Status200OK, "application/json")
        .HasApiVersion(ApiVersions.V1)
        .WithTags(Tags.Wallets);
    }
}
