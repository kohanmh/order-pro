using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.BuildingBlocks.Application.Pagination;

namespace OrderPro.Modules.Catalog.Application.Homepage.Queries.GetAdminHomepageSections;

public sealed record GetAdminHomepageSectionsQuery(
    int Page,
    int PageSize,
    string SearchTerm = "") : IQuery<PaginatedResult<HomepageSectionAdminResponse>>;

public sealed record HomepageSectionAdminResponse(
    Guid Id,
    string Title,
    string DisplayType,
    int MaxProducts,
    Guid? CategoryId,
    int SortOrder,
    bool IsActive,
    DateTime? StartsAtUtc,
    DateTime? EndsAtUtc,
    IReadOnlyList<Guid> ProductIds,
    IReadOnlyList<Guid> CustomerIds,
    IReadOnlyList<Guid> CustomerCategoryIds,
    IReadOnlyList<Guid> StoreCategoryIds,
    DateTime CreatedAtUtc,
    DateTime UpdatedAtUtc,
    string RowVersion);
