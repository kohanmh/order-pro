using OrderPro.BuildingBlocks.Domain;
using OrderPro.BuildingBlocks.Presentation.Endpoints;
using OrderPro.BuildingBlocks.Presentation.Results;
using MediatR;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using OrderPro.Modules.Engagement.Application.Discounts.Commands.ReserveDiscounts;
using OrderPro.Modules.Engagement.Application.Discounts.Shared;

namespace OrderPro.Modules.Engagement.Presentation.Discounts;

internal sealed class ReserveDiscounts : IEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder app)
    {
        app.MapPost("engagement/discounts/reserve", async (
            Request request,
            ISender sender,
            CancellationToken cancellationToken) =>
        {
            Result<DiscountReservationResponse> result = await sender.Send(
                new ReserveDiscountsCommand(request.OrderId, request.IdempotencyKey, request.Quote),
                cancellationToken);

            return result.Match(Results.Ok, ApiResults.Problem);
        })
        .RequireAuthorization(Permissions.CustomerCartsWrite)
        .HasApiVersion(ApiVersions.V1)
        .WithTags(Tags.Discounts);
    }

    internal sealed class Request
    {
        public Guid OrderId { get; init; }
        public string IdempotencyKey { get; init; } = string.Empty;
        public QuoteDiscountsInput Quote { get; init; } = new(null, [], [], null, [], []);
    }
}
