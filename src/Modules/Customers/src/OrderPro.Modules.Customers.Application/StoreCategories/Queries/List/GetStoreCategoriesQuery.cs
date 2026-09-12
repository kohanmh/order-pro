using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.BuildingBlocks.Application.Pagination;

namespace OrderPro.Modules.Customers.Application.StoreCategories.Queries.List;

public sealed record GetStoreCategoriesQuery(
    int Page,
    int PageSize,
    string? SearchTerm = null) : IQuery<PaginatedResult<StoreCategoryItemResponse>>;