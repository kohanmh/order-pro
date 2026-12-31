using OrderPro.Modules.Engagement.Application.Discounts.Queries.GetAdminDiscount;
using OrderPro.Modules.Engagement.Application.Discounts.Queries.GetAdminDiscounts;

namespace OrderPro.Modules.Engagement.Application.Discounts.Queries;

internal interface IDiscountAdminQueryRepository : IQueryRepository
{
    Task<DiscountAdminDetailReadData> GetDetailAsync(Guid id, string? category, CancellationToken cancellationToken);

    Task<(int TotalCount, IReadOnlyList<GetAdminDiscountsDataRow> Items)> GetPageAsync(
        string term, string? category, bool? isActive, DateTime? activeFromUtc, DateTime? activeToUtc, Guid? vendorId,
        int page, int pageSize, CancellationToken cancellationToken);
}

internal sealed record DiscountAdminDetailReadData(
    DiscountAdminDetailDataRow? Header,
    IReadOnlyList<DiscountAdminProductRow> Products,
    Guid[] CategoryIds,
    Guid[] CustomerIds,
    Guid[] CustomerCategoryIds,
    Guid[] StoreCategoryIds,
    Guid[] VendorIds,
    IReadOnlyList<DiscountAdminTierRow> Tiers,
    IReadOnlyList<DiscountAdminGiftOptionRow> Options,
    IReadOnlyList<DiscountAdminGiftItemRow> Items,
    IReadOnlyList<DiscountAdminTierProductRow> TierProducts);