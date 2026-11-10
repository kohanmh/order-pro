using OrderPro.BuildingBlocks.Domain;
using OrderPro.BuildingBlocks.Presentation.Endpoints;
using OrderPro.BuildingBlocks.Presentation.Results;
using MediatR;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using OrderPro.Modules.Engagement.Application.Promotions.Commands.ReservePromotion;

namespace OrderPro.Modules.Engagement.Presentation.Promotions;

internal sealed class ReservePromotion : IEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder app)
    {
        app.MapPost("engagement/promotions/reserve", async (
            Request request,
            ISender sender,
            CancellationToken cancellationToken) =>
        {
            Result<PromotionReservationResponse> result = await sender.Send(
                new ReservePromotionCommand(
                    request.Code,
                    request.Subtotal,
                    request.IdempotencyKey,
                    request.OrderId,
                    request.CustomerId),
                cancellationToken);

            return result.Match(Results.Ok, ApiResults.Problem);
        })
        .RequireAuthorization(Permissions.CustomerCartsWrite)
        .HasApiVersion(ApiVersions.V1)
        .WithTags(Tags.Promotions);
    }

    internal sealed class Request
    {
        public string Code { get; init; } = string.Empty;
        public decimal Subtotal { get; init; }
        public string IdempotencyKey { get; init; } = string.Empty;
        public Guid? OrderId { get; init; }
        public Guid? CustomerId { get; init; }
    }
}
