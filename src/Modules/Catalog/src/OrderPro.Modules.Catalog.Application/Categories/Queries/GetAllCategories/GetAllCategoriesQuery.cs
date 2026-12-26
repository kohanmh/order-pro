namespace OrderPro.Modules.Catalog.Application.Categories.Queries.GetAllCategories;

public sealed record GetAllCategoriesQuery(Guid? ParentId, string SearchTerm = "")
    : IQuery<IReadOnlyList<AllCategoryResponse>>;
