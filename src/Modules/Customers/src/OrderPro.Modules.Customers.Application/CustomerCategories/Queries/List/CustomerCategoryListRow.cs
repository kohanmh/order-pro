using OrderPro.BuildingBlocks.Application.Pagination;
using OrderPro.BuildingBlocks.Domain;

namespace OrderPro.Modules.Customers.Application.CustomerCategories.Queries.List;

internal sealed record CustomerCategoryListRow(
    Guid Id,
    string Name,
     string Slug,
    string Color,
     bool IsActive);
