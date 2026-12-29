namespace OrderPro.Modules.Catalog.Application.Categories.Queries.GetAdminCategory;

public sealed record GetAdminCategoryQuery(
    Guid Id, bool CanReadOrderMethodNames = false) : IQuery<CategoryAdminDetailResponse>;
