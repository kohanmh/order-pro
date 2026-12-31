using OrderPro.Modules.Engagement.Domain.Promotions;
using OrderPro.BuildingBlocks.Application.Clock;
using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.BuildingBlocks.Domain;

namespace OrderPro.Modules.Engagement.Application.Promotions.Queries.QuotePromotion;

internal sealed class QuotePromotionQueryHandler(
    IPromotionCommandRepository promotionRepository,
    IDateTimeProvider dateTimeProvider)
    : IQueryHandler<QuotePromotionQuery, PromotionQuoteResponse>
{
    public async Task<Result<PromotionQuoteResponse>> Handle(
        QuotePromotionQuery request,
        CancellationToken cancellationToken)
    {
        if (request.Subtotal < 0)
        {
            return Result.Failure<PromotionQuoteResponse>(PromotionErrors.InvalidConfiguration);
        }

        Promotion? promotion = await promotionRepository.GetByCodeAsync(
            (request.Code ?? string.Empty).Trim().ToUpperInvariant(),
            cancellationToken);
        if (promotion is null)
        {
            return Result.Failure<PromotionQuoteResponse>(PromotionErrors.CodeNotFound);
        }

        decimal amount = promotion.Quote(request.Subtotal, request.AtUtc ?? dateTimeProvider.UtcNow);
        bool eligible = amount > 0 && promotion.HasCapacity(amount);
        return new PromotionQuoteResponse(
            promotion.Id,
            promotion.Code,
            eligible ? amount : 0,
            eligible,
            eligible ? string.Empty : "not_eligible_or_capacity_unavailable");
    }
}
