using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.Modules.Engagement.Application.Discounts.Shared;
using OrderPro.Modules.Engagement.Application.Promotions.Queries.PreviewProductPrices;

namespace OrderPro.Modules.Engagement.Application.Discounts.Queries.PriceCart;

public sealed record PriceCartQuery(
    IReadOnlyList<PreviewProductPriceItem> PreviewItems,
    QuoteDiscountsInput? Quote,
    Guid? CustomerId,
    IReadOnlyList<Guid> CustomerCategoryIds,
    IReadOnlyList<Guid> StoreCategoryIds,
    IReadOnlyList<string>? CouponCodes,
    Guid? StoreId = null,
    Guid UserId = default,
    bool ResolveAudienceFromServer = false) : IQuery<PriceCartResponse>;

public sealed record PriceCartResponse(
    IReadOnlyList<ProductPricePreviewItemResponse> Previews,
    DiscountQuoteResponse? Quote);
