using OrderPro.BuildingBlocks.Domain;
using OrderPro.BuildingBlocks.Presentation.Endpoints;
using OrderPro.BuildingBlocks.Presentation.Results;
using MediatR;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using OrderPro.Modules.Finance.Application.Wallets;
using OrderPro.Modules.Finance.Application.Wallets.Commands.OpenWallet;

namespace OrderPro.Modules.Finance.Presentation.Wallets;

internal sealed class PostOpenWallet : IEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder app)
    {
        app.MapPost("finance/wallets", async (
            Request body,
            ISender sender,
            CancellationToken cancellationToken) =>
        {
            Result<WalletOperationResponse> result = await sender.Send(
                new OpenWalletCommand(body.CustomerId, body.OpeningBalanceMinorUnits, body.IdempotencyKey),
                cancellationToken);
            return result.Match(FinanceHttp.Created, ApiResults.Problem);
        })
        .RequireAuthorization(Permissions.WalletsWrite)
        .Produces<Result<WalletOperationResponse>>(StatusCodes.Status201Created, "application/json")
        .HasApiVersion(ApiVersions.V1)
        .WithTags(Tags.Wallets);
    }

    internal sealed record Request(Guid CustomerId, long OpeningBalanceMinorUnits, string IdempotencyKey);
}
