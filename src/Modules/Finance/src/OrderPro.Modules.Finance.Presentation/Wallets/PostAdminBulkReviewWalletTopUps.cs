using System.Security.Claims;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.BuildingBlocks.Presentation.Endpoints;
using OrderPro.BuildingBlocks.Presentation.Results;
using MediatR;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using OrderPro.Modules.Finance.Application.Wallets.Commands.BulkReviewWalletTopUps;

namespace OrderPro.Modules.Finance.Presentation.Wallets;

internal sealed class PostAdminBulkReviewWalletTopUps : IEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder app)
    {
        app.MapPost("finance/admin/wallet-topups/bulk-review", async (
            Request body,
            ClaimsPrincipal claims,
            ISender sender,
            CancellationToken cancellationToken) =>
        {
            if (!CurrentUser.TryGetId(claims, out Guid actorId))
            {
                return Results.Unauthorized();
            }

            IReadOnlyList<BulkReviewWalletTopUpLine> lines = (body.Lines ?? [])
                .Select(x => new BulkReviewWalletTopUpLine(x.TopUpId, x.RowVersion))
                .ToList();

            Result<BulkReviewWalletTopUpsResponse> result = await sender.Send(
                new BulkReviewWalletTopUpsCommand(
                    actorId,
                    body.Approve,
                    body.ReviewNote ?? string.Empty,
                    body.IdempotencyKey,
                    lines),
                cancellationToken);
            return result.Match(Results.Ok, ApiResults.Problem);
        })
        .RequireAuthorization(Permissions.TopUpsReview)
        .Produces<Result<BulkReviewWalletTopUpsResponse>>(StatusCodes.Status200OK, "application/json")
        .HasApiVersion(ApiVersions.V1)
        .WithTags(Tags.Wallets);
    }

    internal sealed record LineRequest(Guid TopUpId, string RowVersion);

    internal sealed record Request(
        bool Approve,
        string? ReviewNote,
        string IdempotencyKey,
        IReadOnlyList<LineRequest>? Lines);
}
