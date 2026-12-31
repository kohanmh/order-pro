using OrderPro.BuildingBlocks.Domain;
using OrderPro.BuildingBlocks.Presentation.Endpoints;
using OrderPro.BuildingBlocks.Presentation.Results;
using MediatR;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using OrderPro.Modules.Engagement.Application.Promotions.Queries.QuotePromotion;

namespace OrderPro.Modules.Engagement.Presentation.Promotions;

internal sealed class QuotePromotion : IEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder app)
    {
        app.MapPost("engagement/promotions/quote", async (
            Request request,
            ISender sender,
            CancellationToken cancellationToken) =>
        {
            Result<PromotionQuoteResponse> result = await sender.Send(
                new QuotePromotionQuery(request.Code, request.Subtotal, request.AtUtc),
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
        public DateTime? AtUtc { get; init; }
    }
}
