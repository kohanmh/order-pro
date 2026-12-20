using OrderPro.Modules.Customers.Domain.StoreCategories;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.BuildingBlocks.Application.Pagination;

namespace OrderPro.Modules.Customers.Application.StoreCategories.Queries.GetAll;

internal sealed record StoreCategorySearchRow(Guid Id, string Name, DateTime CreatedAt);
