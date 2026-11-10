using System.Security.Claims;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.BuildingBlocks.Presentation.Endpoints;
using MediatR;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using OrderPro.Modules.Finance.Application.Abstractions.Wallets;
using OrderPro.Modules.Finance.Application.Wallets.Queries.GetWalletReceiptByPath;

namespace OrderPro.Modules.Finance.Presentation.Wallets;

internal sealed class GetWalletReceiptByPath : IEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder app)
    {
        app.MapGet("finance/wallet-receipts/{**receiptPath}", async (
            string receiptPath,
            ClaimsPrincipal claims,
            HttpContext httpContext,
            ISender sender,
            IWalletReceiptStore? store,
            CancellationToken cancellationToken) =>
        {
            if (!CurrentUser.TryGetId(claims, out Guid actorId))
            {
                return Results.Unauthorized();
            }

            Result<Application.Wallets.WalletReceiptResponse> result = await sender.Send(
                new GetWalletReceiptByPathQuery(
                    receiptPath,
                    actorId,
                    CurrentUser.CanReadFinance(claims),
                    AccessToken.From(httpContext)),
                cancellationToken);
            return await WalletReceiptHttp.RespondAsync(result, store, httpContext, cancellationToken);
        })
        .RequireAuthorization(Permissions.CustomerFinanceRead)
        .HasApiVersion(ApiVersions.V1)
        .WithTags(Tags.Wallets);
    }
}
