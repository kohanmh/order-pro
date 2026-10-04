using OrderPro.BuildingBlocks.Application.Messaging;

namespace OrderPro.Modules.Catalog.Application.Categories.Queries.GetAdminCategory;

public sealed record GetAdminCategoryQuery(Guid Id) : IQuery<CategoryAdminDetailResponse>;
