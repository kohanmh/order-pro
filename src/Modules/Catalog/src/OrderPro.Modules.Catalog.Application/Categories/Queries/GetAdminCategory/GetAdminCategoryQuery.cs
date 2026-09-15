using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.Modules.Catalog.Application.Categories.Queries.GetAdminCategories;

namespace OrderPro.Modules.Catalog.Application.Categories.Queries.GetAdminCategory;

public sealed record GetAdminCategoryQuery(Guid Id) : IQuery<CategoryAdminResponse>;
