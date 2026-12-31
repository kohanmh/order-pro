using OrderPro.Modules.Engagement.Domain.Discounts;
using OrderPro.BuildingBlocks.Application.Clock;
using OrderPro.BuildingBlocks.Application.Data;
using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.Engagement.Application.Abstractions.Discounts;

namespace OrderPro.Modules.Engagement.Application.Promotions.Queries.ValidateCoupon;

internal sealed class ValidateCouponQueryHandler(
    IDiscountSchemeQueryRepository schemes,
    IDateTimeProvider dateTimeProvider)
    : IQueryHandler<ValidateCouponQuery, CouponValidationResponse>
{
    public async Task<Result<CouponValidationResponse>> Handle(
        ValidateCouponQuery request,
        CancellationToken cancellationToken)
    {
        DateTime now = dateTimeProvider.UtcNow;
        IReadOnlyList<DiscountCandidate> candidates = await schemes.LoadAllAsync(cancellationToken);
        CouponValidation value = CouponValidationPolicy.Validate(
            request.Code,
            candidates.Select(x => x.Scheme),
            now);
        return new CouponValidationResponse(value.Valid, value.DiscountId, value.Message);
    }
}
