using OrderPro.BuildingBlocks.Domain;
using OrderPro.BuildingBlocks.Presentation.Endpoints;
using OrderPro.BuildingBlocks.Presentation.Results;
using MediatR;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using OrderPro.Modules.Engagement.Application.Promotions.Commands.ReservePromotion;
using OrderPro.Modules.Engagement.Application.Promotions.Commands.TransitionPromotion;

namespace OrderPro.Modules.Engagement.Presentation.Promotions;

internal sealed class CommitPromotion : IEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder app)
    {
        app.MapPost("engagement/promotions/commit", async (
            Request request,
            ISender sender,
            CancellationToken cancellationToken) =>
        {
            Result<PromotionReservationResponse> result = await sender.Send(
                new TransitionPromotionCommand(request.ReservationId, request.IdempotencyKey, true),
                cancellationToken);

            return result.Match(Results.Ok, ApiResults.Problem);
        })
        .RequireAuthorization(Permissions.CustomerCheckoutWrite)
        .HasApiVersion(ApiVersions.V1)
        .WithTags(Tags.Promotions);
    }

    internal sealed class Request
    {
        public Guid ReservationId { get; init; }
        public string IdempotencyKey { get; init; } = string.Empty;
    }
}
