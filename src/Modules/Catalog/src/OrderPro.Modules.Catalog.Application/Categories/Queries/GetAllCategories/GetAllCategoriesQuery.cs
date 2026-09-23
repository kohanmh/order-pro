using OrderPro.BuildingBlocks.Application.Messaging;

namespace OrderPro.Modules.Catalog.Application.Categories.Queries.GetAllCategories;

public sealed record GetAllCategoriesQuery(Guid? ParentId)
    : IQuery<IReadOnlyList<AllCategoryResponse>>;
