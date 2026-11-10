using OrderPro.BuildingBlocks.Domain;
using OrderPro.BuildingBlocks.Presentation.Endpoints;
using OrderPro.BuildingBlocks.Presentation.Results;
using MediatR;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using OrderPro.Modules.Engagement.Application.Discounts.Queries.QuoteDiscounts;
using OrderPro.Modules.Engagement.Application.Discounts.Shared;

namespace OrderPro.Modules.Engagement.Presentation.Discounts;

internal sealed class QuoteDiscounts : IEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder app)
    {
        app.MapPost("engagement/discounts/quote", async (
            Request request,
            ISender sender,
            CancellationToken cancellationToken) =>
        {
            Result<DiscountQuoteResponse> result = await sender.Send(
                new QuoteDiscountsQuery(new QuoteDiscountsInput(
                    request.CustomerId,
                    request.CustomerCategoryIds ?? [],
                    request.StoreCategoryIds ?? [],
                    request.PaymentMethodId,
                    request.CouponCodes ?? [],
                    request.Lines ?? [])),
                cancellationToken);

            return result.Match(Results.Ok, ApiResults.Problem);
        })
        .RequireAuthorization(Permissions.CustomerCartsWrite)
        .HasApiVersion(ApiVersions.V1)
        .WithTags(Tags.Discounts);
    }

    internal sealed class Request
    {
        public Guid? CustomerId { get; init; }
        public IReadOnlyList<Guid>? CustomerCategoryIds { get; init; }
        public IReadOnlyList<Guid>? StoreCategoryIds { get; init; }
        public Guid? PaymentMethodId { get; init; }
        public IReadOnlyList<string>? CouponCodes { get; init; }
        public IReadOnlyList<QuoteDiscountLine>? Lines { get; init; }
    }
}
