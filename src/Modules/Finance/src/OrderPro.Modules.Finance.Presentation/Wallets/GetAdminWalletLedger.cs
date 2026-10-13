using OrderPro.BuildingBlocks.Domain;
using OrderPro.BuildingBlocks.Presentation.Endpoints;
using OrderPro.BuildingBlocks.Presentation.Results;
using MediatR;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using OrderPro.Modules.Finance.Application.Abstractions.Concurrency;
using OrderPro.Modules.Finance.Application.Wallets;
using OrderPro.Modules.Finance.Application.Wallets.Queries.GetWalletLedger;

namespace OrderPro.Modules.Finance.Presentation.Wallets;

internal sealed class GetAdminWalletLedger : IEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder app)
    {
        app.MapGet("finance/admin/wallet-ledger", async (
            Guid? customerId,
            string? cursor,
            int? limit,
            ISender sender,
            CancellationToken cancellationToken) =>
        {

            Result<FinancePageResponse<WalletLedgerResponse>> result = await sender.Send(
                new GetWalletLedgerQuery(customerId, cursor, limit),
                cancellationToken);
            return result.Match(Results.Ok, ApiResults.Problem);
        })
        .RequireAuthorization(Permissions.Read)
        .Produces<Result<FinancePageResponse<WalletLedgerResponse>>>(StatusCodes.Status200OK, "application/json")
        .HasApiVersion(ApiVersions.V1)
        .WithTags(Tags.Wallets);
    }
}
