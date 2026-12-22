using OrderPro.BuildingBlocks.Application.Messaging;

namespace OrderPro.Modules.Engagement.Application.Promotions.Queries.GetAmazingProductCandidates;

public sealed record GetAmazingProductCandidatesQuery(
    Guid CustomerId,
    IReadOnlyList<Guid> CustomerCategoryIds,
    IReadOnlyList<Guid> StoreCategoryIds,
    IReadOnlyList<string>? CouponCodes = null,
    Guid? StoreId = null,
    int Page = 1,
    int PageSize = 10,
    Guid? VendorBranchId = null,
    IReadOnlyList<Guid>? BrandIds = null,
    IReadOnlyList<Guid>? VendorIds = null,
    IReadOnlyList<Guid>? CategoryIds = null,
    string? Sort = null,
    Guid UserId = default) : IQuery<AmazingProductCandidatesResponse>;
