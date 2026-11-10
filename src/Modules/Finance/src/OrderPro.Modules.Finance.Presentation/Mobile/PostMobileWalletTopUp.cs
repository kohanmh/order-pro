using System.Security.Claims;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.BuildingBlocks.Presentation.Endpoints;
using OrderPro.BuildingBlocks.Presentation.Results;
using MediatR;
using OrderPro.Modules.Finance.Application.Wallets;
using OrderPro.Modules.Finance.Application.Wallets.Commands.SubmitPortalWalletTopUp;

namespace OrderPro.Modules.Finance.Presentation.Mobile;

internal sealed class PostMobileWalletTopUp : IEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder app)
    {
        app.MapPost("mobile/portal/wallet/topups", async (
            Request body,
            ClaimsPrincipal claims,
            HttpContext httpContext,
            ISender sender,
            CancellationToken cancellationToken) =>
        {
            if (!CurrentUser.TryGetId(claims, out Guid actorId))
            {
                return Results.Unauthorized();
            }

            Result<WalletTopUpResponse> result = await sender.Send(
                new SubmitPortalWalletTopUpCommand(
                    actorId,
                    AccessToken.From(httpContext),
                    body.CustomerId,
                    body.AmountMinorUnits,
                    body.ReferenceNumber,
                    body.ReceiptObjectKey,
                    body.Note ?? string.Empty,
                    body.IdempotencyKey),
                cancellationToken);
            return result.Match(Results.Ok, ApiResults.Problem);
        })
        .RequireAuthorization(Permissions.CustomerFinanceWrite)
        .HasApiVersion(ApiVersions.V1)
        .WithTags(Tags.Wallets);
    }

    internal sealed record Request(
        Guid CustomerId,
        long AmountMinorUnits,
        string ReferenceNumber,
        string? ReceiptObjectKey,
        string? Note,
        string IdempotencyKey);
}
