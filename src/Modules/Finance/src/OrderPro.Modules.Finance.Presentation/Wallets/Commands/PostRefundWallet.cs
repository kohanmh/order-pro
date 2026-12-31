using OrderPro.BuildingBlocks.Domain;
using OrderPro.BuildingBlocks.Presentation.Endpoints;
using OrderPro.BuildingBlocks.Presentation.Results;
using MediatR;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using OrderPro.Modules.Finance.Application.Wallets;
using OrderPro.Modules.Finance.Application.Wallets.Commands.RefundWallet;

namespace OrderPro.Modules.Finance.Presentation.Wallets;

internal sealed class PostRefundWallet : IEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder app)
    {
        app.MapPost("finance/wallets/refund", async (
            Request body,
            ISender sender,
            CancellationToken cancellationToken) =>
        {
            Result<WalletOperationResponse> result = await sender.Send(
                new RefundWalletCommand(
                    body.CustomerId,
                    body.OrderId,
                    body.AmountMinorUnits,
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
        Guid OrderId,
        long AmountMinorUnits,
        string IdempotencyKey);
}
