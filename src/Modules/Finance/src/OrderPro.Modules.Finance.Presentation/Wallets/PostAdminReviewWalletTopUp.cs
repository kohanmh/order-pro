using System.Security.Claims;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.BuildingBlocks.Presentation.Endpoints;
using OrderPro.BuildingBlocks.Presentation.Results;
using MediatR;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using OrderPro.Modules.Finance.Application.Wallets;
using OrderPro.Modules.Finance.Application.Wallets.Commands.ReviewWalletTopUp;

namespace OrderPro.Modules.Finance.Presentation.Wallets;

internal sealed class PostAdminReviewWalletTopUp : IEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder app)
    {
        app.MapPost("finance/admin/wallet-topups/{id:guid}/review", async (
            Guid id,
            Request body,
            ClaimsPrincipal claims,
            ISender sender,
            CancellationToken cancellationToken) =>
        {
            if (!CurrentUser.IsFinanceAdmin(claims))
            {
                return Results.Forbid();
            }

            if (!CurrentUser.TryGetId(claims, out Guid actorId))
            {
                return Results.Unauthorized();
            }

            Result<WalletTopUpResponse> result = await sender.Send(
                new ReviewWalletTopUpCommand(
                    actorId,
                    id,
                    body.Approve,
                    body.ReviewNote,
                    body.RowVersion,
                    body.IdempotencyKey),
                cancellationToken);
            return result.Match(Results.Ok, ApiResults.Problem);
        })
        .RequireAuthorization()
        .Produces<Result<WalletTopUpResponse>>(StatusCodes.Status200OK, "application/json")
        .HasApiVersion(ApiVersions.V1)
        .WithTags(Tags.Wallets);
    }

    internal sealed record Request(
        bool Approve,
        string ReviewNote,
        string RowVersion,
        string IdempotencyKey);
}
