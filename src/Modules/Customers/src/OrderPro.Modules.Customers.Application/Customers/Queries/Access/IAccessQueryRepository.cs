using OrderPro.BuildingBlocks.Application.Data;
using OrderPro.Modules.Customers.Application.Customers.Queries.CanAccessStoreOrderHistory;
using OrderPro.Modules.Customers.Application.Customers.Queries.GetDiscountAudience;
using OrderPro.Modules.Customers.Application.Customers.Queries.GetOrderableBranches;
using OrderPro.Modules.Customers.Application.Customers.Queries.GetStoreAccessGrants;
using OrderPro.Modules.Customers.Domain.Customers;
using OrderPro.Modules.Customers.Domain.StoreCategories;
using OrderPro.Modules.Customers.Domain.Stores;
using OrderPro.Modules.Customers.Domain.Stores.StoreMethodRestrictions;

namespace OrderPro.Modules.Customers.Application.Customers.Queries.Access;

internal interface IAccessQueryRepository : IQueryRepository
{
    Task<bool> IsMemberAsync(Guid userId, Guid customerId, CancellationToken cancellationToken);

    Task<bool> CanAccessStoreOrderHistoryAsync(Guid userId, Guid customerId, Guid storeId, CancellationToken cancellationToken);

    Task<CustomerAccessState?> GetCurrentCustomerAccessAsync(
        Guid? userId, Guid customerId, CancellationToken cancellationToken);

    Task<IReadOnlyList<StoreAccessState>> GetCurrentStoresAsync(
        Guid? userId, Guid customerId, Guid? storeId, CancellationToken cancellationToken);

    Task<IReadOnlyList<StoreAccessGrantRow>> GetStoreAccessGrantsAsync(Guid userId, CancellationToken cancellationToken);

    Task<DiscountCustomerRow?> GetDiscountCustomerAsync(Guid customerId, CancellationToken cancellationToken);

    Task<DiscountStoreRow?> GetDiscountStoreAsync(Guid storeId, CancellationToken cancellationToken);

    Task<IReadOnlyList<Guid>> GetDiscountCustomerCategoryIdsAsync(Guid customerId, CancellationToken cancellationToken);

    Task<IReadOnlyList<Guid>> GetDiscountStoreCategoryIdsAsync(Guid storeId, CancellationToken cancellationToken);

    Task<IReadOnlyList<DiscountRestrictionRow>> GetDiscountStoreRestrictionsAsync(
        Guid storeId,
        Guid[] storeCategories,
        CancellationToken cancellationToken);

    Task<IReadOnlyList<OrderableBranchRow>> GetOrderableBranchLinksAsync(Guid storeId, CancellationToken cancellationToken);

}
