using System.Security.Claims;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.BuildingBlocks.Presentation.Endpoints;
using OrderPro.BuildingBlocks.Presentation.Results;
using MediatR;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using OrderPro.Modules.Finance.Application.Wallets.Queries.GetWalletTopUpReceipt;

namespace OrderPro.Modules.Finance.Presentation.Wallets;

internal sealed class GetWalletTopUpReceipt : IEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder app)
    {
        app.MapGet("finance/wallet-topups/{id:guid}/receipt", async (
            Guid id,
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
                new GetWalletTopUpReceiptQuery(id, actorId, financeAdmin),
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
