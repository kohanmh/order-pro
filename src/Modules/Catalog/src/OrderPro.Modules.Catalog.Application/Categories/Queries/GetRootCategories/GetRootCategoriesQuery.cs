using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.BuildingBlocks.Application.Pagination;
using OrderPro.Modules.Catalog.Application.Categories.Queries.GetCategories;

namespace OrderPro.Modules.Catalog.Application.Categories.Queries.GetRootCategories;

public sealed record GetRootCategoriesQuery(
    int Page,
    int PageSize,
    string SearchTerm = "") : IQuery<PaginatedResult<CategoryItemResponse>>;
