using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.BuildingBlocks.Application.Pagination;

namespace OrderPro.Modules.Catalog.Application.Categories.Queries.GetCategories;

public sealed record GetCategoriesQuery(
    int Page,
    int PageSize,
    string SearchTerm = "") : IQuery<PaginatedResult<CategoryItemResponse>>;
