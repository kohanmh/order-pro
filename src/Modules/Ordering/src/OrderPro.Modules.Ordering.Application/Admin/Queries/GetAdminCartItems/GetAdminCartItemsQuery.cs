using OrderPro.BuildingBlocks.Application.Pagination;

namespace OrderPro.Modules.Ordering.Application.Admin.Queries.GetAdminCartItems;

public sealed record GetAdminCartItemsQuery(
    int Page,
    int PageSize,
    Guid? CartId,
    string SearchTerm = "")
    : IQuery<PaginatedResult<AdminCartItemResponse>>;
