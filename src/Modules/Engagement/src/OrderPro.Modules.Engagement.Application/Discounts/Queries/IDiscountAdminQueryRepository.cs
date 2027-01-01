using OrderPro.Modules.Customers.PublicApi;
using OrderPro.Modules.Engagement.Application.Discounts.Queries.GetAdminDiscount;
using OrderPro.Modules.Engagement.Application.Discounts.Queries.GetAdminDiscounts;

namespace OrderPro.Modules.Engagement.Application.Discounts.Queries;

internal interface IDiscountAdminQueryRepository : IQueryRepository
{
    Task<Guid[]> GetCandidateIdsAsync(DiscountAdminPageFilter filter, CancellationToken cancellationToken);
    Task<DiscountScope[]> LoadScopesAsync(IEnumerable<Guid> ids, CancellationToken cancellationToken);
    Task<DiscountAdminScopeSummary[]> LoadSummariesAsync(IEnumerable<Guid> ids, CancellationToken cancellationToken);
    Task<bool> IsVolumeAsync(Guid id, CancellationToken cancellationToken);
    Task<(int TotalCount, IReadOnlyList<GetAdminDiscountsDataRow> Items)> GetPageAsync(
        DiscountAdminPageFilter filter, int page, int pageSize, Guid[]? matchIds, CancellationToken cancellationToken);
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
internal sealed record DiscountAdminPageFilter(string Search, string? Category, bool? IsActive,
    DateTime? ActiveFromUtc, DateTime? ActiveToUtc, Guid? VendorId, DateTime Now,
    string? PlanStatus, string? SortBy, string? SortDirection);
internal sealed record DiscountAdminScopeSummary(Guid Id, Guid[] Vendors, bool IsPublic);