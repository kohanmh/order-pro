using System.Security.Claims;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.BuildingBlocks.Presentation.Endpoints;
using OrderPro.BuildingBlocks.Presentation.Results;
using MediatR;
using OrderPro.Modules.Finance.Application.Wallets;
using OrderPro.Modules.Finance.Application.Wallets.Queries.GetMobileWallet;
using OrderPro.Modules.Finance.Application.Wallets.Queries.GetWalletPortal;

namespace OrderPro.Modules.Finance.Presentation.Mobile;

internal sealed class GetMobileWallet : IEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder app)
    {
        app.MapGet("mobile/portal/wallet", async (
            Guid customerId,
            ClaimsPrincipal claims,
            HttpContext httpContext,
            ISender sender,
            CancellationToken cancellationToken) =>
        {
            if (!CurrentUser.TryGetId(claims, out Guid actorId))
            {
                return Results.Unauthorized();
            }

            Result<WalletPortalResponse> result = await sender.Send(
                new GetWalletPortalQuery(
                    customerId,
                    actorId,
                    CurrentUser.IsCustomerAdmin(claims),
                    AccessToken.From(httpContext)),
                cancellationToken);
            if (result.IsFailure)
            {
                return ApiResults.Problem(result);
            }

            return Results.Ok(MobileWalletMapping.From(result.Value));
        })
        .RequireAuthorization(Permissions.CustomerFinanceRead)
        .HasApiVersion(ApiVersions.V1)
        .WithTags(Tags.Wallets);
    }
}
