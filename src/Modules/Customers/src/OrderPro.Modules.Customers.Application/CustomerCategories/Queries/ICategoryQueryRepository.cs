using OrderPro.BuildingBlocks.Application.Data;
using OrderPro.Modules.Customers.Application.CustomerCategories.Queries.Get;
using OrderPro.Modules.Customers.Application.CustomerCategories.Queries.GetAll;
using OrderPro.Modules.Customers.Application.CustomerCategories.Queries.GetCustomerCategoriesByIds;
using OrderPro.Modules.Customers.Application.CustomerCategories.Queries.List;
using OrderPro.Modules.Customers.Application.Customers.Queries.ResolveCampaignUsers;
using OrderPro.Modules.Customers.Application.Customers.Queries.ValidateCampaignCategories;
using OrderPro.Modules.Customers.Application.StoreCategories.Queries.Get;
using OrderPro.Modules.Customers.Application.StoreCategories.Queries.GetAll;
using OrderPro.Modules.Customers.Application.StoreCategories.Queries.GetStoreCategoriesByIds;
using OrderPro.Modules.Customers.Application.StoreCategories.Queries.List;
using OrderPro.Modules.Customers.Domain.CustomerCategories;
using OrderPro.Modules.Customers.Domain.StoreCategories;

namespace OrderPro.Modules.Customers.Application.CustomerCategories.Queries;

internal interface ICategoryQueryRepository : IQueryRepository
{
    Task<CustomerCategoryDetailRow?> GetCustomerCategoryAsync(Guid id, CancellationToken cancellationToken);

    Task<IReadOnlyList<CustomerCategoryLookupResponse>> GetAllCustomerCategoriesAsync(bool onlyActive, CancellationToken cancellationToken);

    Task<IReadOnlyList<CategoryNameResponse>> GetCustomerCategoriesByIdsAsync(IReadOnlyList<Guid> ids, CancellationToken cancellationToken);

    Task<IReadOnlyList<CategoryNameResponse>> GetStoreCategoriesByIdsAsync(IReadOnlyList<Guid> ids, CancellationToken cancellationToken);

    Task<IReadOnlyList<StoreCategorySearchRow>> SearchStoreCategoriesAsync(
        string? search,
        DateTime? createdAt,
        Guid? id,
        int take,
        CancellationToken cancellationToken);

    Task<StoreCategoryDetailRow?> GetStoreCategoryAsync(Guid id, CancellationToken cancellationToken);

    Task<IReadOnlyList<StoreCategoryRestrictionRow>> GetStoreCategoryRestrictionsAsync(Guid id, CancellationToken cancellationToken);

    Task<(int TotalCount, IReadOnlyList<CustomerCategoryListRow> Items)> GetCustomerCategoryPageAsync(
        string? search,
        int page,
        int pageSize,
        CancellationToken cancellationToken);

    Task<(int TotalCount, IReadOnlyList<StoreCategoryItemResponse> Items)> GetStoreCategoryPageAsync(
        string? search,
        int page,
        int pageSize,
        CancellationToken cancellationToken);

    Task<IReadOnlyList<Guid>> GetCustomerCampaignUsersAsync(Guid[] ids, CancellationToken cancellationToken);

    Task<IReadOnlyList<Guid>> GetStoreCampaignUsersAsync(Guid[] ids, CancellationToken cancellationToken);

    Task<IReadOnlyList<Guid>> GetActiveCustomerCampaignCategoryIdsAsync(Guid[] ids, CancellationToken cancellationToken);

    Task<IReadOnlyList<Guid>> GetExistingStoreCampaignCategoryIdsAsync(Guid[] ids, CancellationToken cancellationToken);
}
