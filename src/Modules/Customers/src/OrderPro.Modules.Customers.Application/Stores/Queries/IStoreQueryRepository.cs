using OrderPro.BuildingBlocks.Application.Data;
using OrderPro.Modules.Customers.Application.Customers.Queries.GetCustomerStores;
using OrderPro.Modules.Customers.Application.Customers.Queries.GetMyStores;
using OrderPro.Modules.Customers.Application.Stores.Queries.FindNearbyActiveStoreIds;
using OrderPro.Modules.Customers.Application.Stores.Queries.GetIntelligenceStores;
using OrderPro.Modules.Customers.Application.Stores.Queries.GetStore;
using OrderPro.Modules.Customers.Application.Stores.Queries.GetStoreCategories;
using OrderPro.Modules.Customers.Application.Stores.Queries.GetStoreOptions;
using OrderPro.Modules.Customers.Application.Stores.Queries.GetStores;
using OrderPro.Modules.Customers.Application.Stores.Queries.GetStoresByCustomerIds;
using OrderPro.Modules.Customers.Application.Stores.Queries.GetStoresByIds;
using OrderPro.Modules.Customers.Application.Stores.Queries.IsActiveStoreForCustomer;
using OrderPro.Modules.Customers.Application.Stores.Queries.SearchStores;
using OrderPro.Modules.Customers.Domain.Customers;
using OrderPro.Modules.Customers.Domain.StoreCategories;
using OrderPro.Modules.Customers.Domain.Stores;

namespace OrderPro.Modules.Customers.Application.Stores.Queries;

internal interface IStoreQueryRepository : IQueryRepository
{
    Task<IReadOnlyList<StoreOptionResponse>> GetStoreOptionsAsync(CancellationToken cancellationToken);

    Task<IReadOnlyList<StoreNameByCustomerRow>> GetStoresByCustomerIdsAsync(
        IReadOnlyList<Guid> customerIds,
        CancellationToken cancellationToken);

    Task<IReadOnlyList<StoreNameResponse>> GetStoresByIdsAsync(IReadOnlyList<Guid> ids, CancellationToken cancellationToken);

    Task<bool> IsActiveStoreForCustomerAsync(Guid customerId, Guid storeId, CancellationToken cancellationToken);

    Task<IReadOnlyList<IntelligenceStoreResponse>> GetIntelligenceStoresAsync(Guid? customerId, CancellationToken cancellationToken);

    Task<IntelligenceStoreResponse?> GetIntelligenceStoreAsync(Guid storeId, CancellationToken cancellationToken);

    Task<IReadOnlyList<StoreSearchRow>> SearchStoresAsync(
        Guid? customerId,
        string? search,
        DateTime? createdAt,
        Guid? id,
        int take,
        CancellationToken cancellationToken);

    Task<bool> ExistsForCustomerLookupAsync(Guid customerId, CancellationToken cancellationToken);

    Task<IReadOnlyList<CustomerStoreResponse>> GetCustomerStoresAsync(Guid customerId, CancellationToken cancellationToken);

    Task<bool> StoreExistsForCategoriesAsync(Guid storeId, CancellationToken cancellationToken);

    Task<IReadOnlyList<StoreCategoryResponse>> GetAssignedStoreCategoriesAsync(Guid storeId, CancellationToken cancellationToken);

    Task<StoreOriginCoordinates?> GetStoreCoordinatesAsync(Guid originStoreId, CancellationToken cancellationToken);

    Task<IReadOnlyList<NearbyStoreCandidate>> FindNearbyStoreCandidatesAsync(
        Guid originStoreId,
        int maxCandidates,
        double minLat,
        double maxLat,
        double minLon,
        double maxLon,
        CancellationToken cancellationToken);

    Task<IReadOnlyList<MyStoreRow>> GetMyStoresAsync(Guid userId, Guid customerId, CancellationToken cancellationToken);

    Task<IReadOnlyList<MyStoreBranchLinkRow>> GetMyStoreBranchLinksAsync(Guid customerId, CancellationToken cancellationToken);

    Task<(int TotalCount, IReadOnlyList<StoreItemResponse> Items)> GetStorePageAsync(
        Guid? customerId,
        string? search,
        int page,
        int pageSize,
        CancellationToken cancellationToken);

    Task<(StoreDetailRow? Store, IReadOnlyList<StoreAssignedCategoryResponse> Categories, IReadOnlyList<StoreMethodRestrictionRow> Restrictions)> GetStoreAsync(
        Guid storeId,
        CancellationToken cancellationToken);
}
