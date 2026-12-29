using OrderPro.Modules.Catalog.Application.Categories.Queries.GetAdminCategory;
using OrderPro.BuildingBlocks.Application.Data;
using OrderPro.Modules.Catalog.Application.Abstractions.Idempotency;
using OrderPro.Modules.Catalog.Application.Categories.Queries.GetAdminCategories;
using OrderPro.Modules.Catalog.Application.Categories.Queries.GetAllCategories;
using OrderPro.Modules.Catalog.Application.Categories.Queries.GetCategories;
using OrderPro.Modules.Catalog.Application.Categories.Queries.GetCategoriesByIds;
using OrderPro.Modules.Catalog.Application.Categories.Queries.GetRootCategories;

namespace OrderPro.Modules.Catalog.Application.Categories.Queries;

internal interface ICategoryQueryRepository : IQueryRepository
{
    Task<List<GetAdminCategoriesQueryHandler.CategoryRow>> GetAdminCategoriesAsync(CancellationToken cancellationToken);

    Task<List<AllCategoryResponse>> GetAllCategoriesAsync(Guid? parentId, string? search, CancellationToken cancellationToken);

    Task<List<GetCategoriesByIdsQueryHandler.CategoryLookupRow>> GetCategoriesByIdsAsync(Guid[] ids, CancellationToken cancellationToken);

    Task<(int TotalCount, List<GetRootCategoriesQueryHandler.CategoryRow> Items)> GetRootCategoriesAsync(string term, string normalized, int page, int pageSize, CancellationToken cancellationToken);

    Task<(int TotalCount, List<GetCategoriesQueryHandler.CategoryRow> Items)> GetCategoriesAsync(string term, string normalized, int page, int pageSize, CancellationToken cancellationToken);

    Task<(GetAdminCategoryQueryHandler.CategoryRow? Header, IReadOnlyList<GetAdminCategoryQueryHandler.RestrictionRow> Children, IReadOnlyList<GetAdminCategoryQueryHandler.RestrictionRow> Related)>
        LoadAdminCategoryAsync(Guid id, CancellationToken cancellationToken);
}
