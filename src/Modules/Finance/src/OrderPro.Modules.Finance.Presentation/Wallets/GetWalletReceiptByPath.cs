using System.Security.Claims;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.BuildingBlocks.Presentation.Endpoints;
using OrderPro.BuildingBlocks.Presentation.Results;
using MediatR;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using OrderPro.Modules.Finance.Application.Wallets.Queries.GetWalletReceiptByPath;

namespace OrderPro.Modules.Finance.Presentation.Wallets;

internal sealed class GetWalletReceiptByPath : IEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder app)
    {
        app.MapGet("finance/wallet-receipts/{**receiptPath}", async (
            string receiptPath,
            ClaimsPrincipal claims,
            ISender sender,
            CancellationToken cancellationToken) =>
        {
            if (!CurrentUser.TryGetId(claims, out Guid actorId))
            {
                return Results.Unauthorized();
            }

            bool financeAdmin = CurrentUser.IsFinanceAdmin(claims);
            Result<Application.Wallets.WalletReceiptResponse> result = await sender.Send(
                new GetWalletReceiptByPathQuery(receiptPath, actorId, financeAdmin),
                cancellationToken);
            return result.Match<Application.Wallets.WalletReceiptResponse, IResult>(
                static receipt => new WalletReceiptResult(receipt),
                ApiResults.Problem);
        })
        .RequireAuthorization()
        .HasApiVersion(ApiVersions.V1)
        .WithTags(Tags.Wallets);
    }
}
