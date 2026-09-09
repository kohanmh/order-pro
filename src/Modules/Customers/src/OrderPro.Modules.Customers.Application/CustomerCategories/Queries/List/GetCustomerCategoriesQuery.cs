using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.BuildingBlocks.Application.Pagination;

namespace OrderPro.Modules.Customers.Application.CustomerCategories.Queries.List;

public sealed record GetCustomerCategoriesQuery(
    int Page,
    int PageSize,
    string? SearchTerm = null) : IQuery<PaginatedResult<CustomerCategoryItemResponse>>;