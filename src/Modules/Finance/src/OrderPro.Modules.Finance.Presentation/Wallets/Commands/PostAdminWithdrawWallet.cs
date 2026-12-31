using OrderPro.BuildingBlocks.Domain;
using OrderPro.BuildingBlocks.Presentation.Endpoints;
using OrderPro.BuildingBlocks.Presentation.Results;
using MediatR;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using OrderPro.Modules.Finance.Application.Wallets;
using OrderPro.Modules.Finance.Application.Wallets.Commands.WithdrawWallet;

namespace OrderPro.Modules.Finance.Presentation.Wallets;

internal sealed class PostAdminWithdrawWallet : IEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder app)
    {
        app.MapPost("finance/admin/wallets/withdraw", async (
            Request body,
            ISender sender,
            CancellationToken cancellationToken) =>
        {

            Result<WalletOperationResponse> result = await sender.Send(
                new WithdrawWalletCommand(
                    body.CustomerId,
                    body.AmountMinorUnits,
                    body.Description,
                    body.IdempotencyKey),
                cancellationToken);
            return result.Match(Results.Ok, ApiResults.Problem);
        })
        .RequireAuthorization(Permissions.WalletsWrite)
        .Produces<Result<WalletOperationResponse>>(StatusCodes.Status200OK, "application/json")
        .HasApiVersion(ApiVersions.V1)
        .WithTags(Tags.Wallets);
    }

    internal sealed record Request(
        Guid CustomerId,
        long AmountMinorUnits,
        string Description,
        string IdempotencyKey);
}
