using MediatR;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.BuildingBlocks.Presentation.Endpoints;
using OrderPro.BuildingBlocks.Presentation.Results;
using OrderPro.Modules.Engagement.Application.Discounts.Queries.QuoteDiscounts;
using OrderPro.Modules.Engagement.Application.Discounts.Shared;

namespace OrderPro.Modules.Engagement.Presentation.Discounts;

internal sealed class QuoteDiscountAlternatives : IEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder app)
    {
        app.MapPost("engagement/discounts/quote-alternatives", async (
            Request request,
            ISender sender,
            CancellationToken cancellationToken) =>
        {
            DiscountQuoteAlternative[] alternatives = (request.Alternatives ?? [])
                .Select(item => new DiscountQuoteAlternative(
                    item.Key,
                    new QuoteDiscountsInput(
                        request.CustomerId,
                        request.CustomerCategoryIds ?? [],
                        request.StoreCategoryIds ?? [],
                        request.PaymentMethodId,
                        request.CouponCodes ?? [],
                        item.Lines ?? [])))
                .ToArray();
            Result<IReadOnlyList<DiscountQuoteAlternativeResponse>> result = await sender.Send(
                new QuoteDiscountAlternativesQuery(alternatives, request.EvaluationTimeUtc),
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
        public IReadOnlyList<Alternative>? Alternatives { get; init; }
        public DateTime? EvaluationTimeUtc { get; init; }
    }

    internal sealed class Alternative
    {
        public Guid Key { get; init; }
        public IReadOnlyList<QuoteDiscountLine>? Lines { get; init; }
    }
}
