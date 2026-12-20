using OrderPro.Modules.Customers.Domain.Customers;

using OrderPro.Modules.Customers.Application.Customers.Queries.Access;

namespace OrderPro.Modules.Customers.Application.Customers.Queries.GetDiscountAudience;

/// <summary>
/// Membership / store ownership / grants check without discount categories,
/// delivery address, or payment-method restriction payloads.
/// </summary>
internal static class StoreOrderableAccess
{
    public static async Task<bool> CanOrderAsync(
        IAccessQueryRepository repository,
        Guid userId,
        Guid customerId,
        Guid storeId,
        bool delegated,
        CancellationToken cancellationToken = default)
    {
        if (userId == Guid.Empty || customerId == Guid.Empty || storeId == Guid.Empty)
        {
            return false;
        }

        OrderableStoreAccessRow? row = await repository.GetOrderableStoreAccessAsync(userId, customerId, storeId, cancellationToken);

        if (row is null || !row.CustomerFound || !row.StoreFound)
        {
            return false;
        }

        return AssistantScopePolicy.CanAccess(
            authenticated: true,
            customerActive: row.CustomerActive,
            customerMember: row.IsMember || delegated,
            storeActive: row.StoreActive,
            storeBelongsToCustomer: row.StoreBelongs,
            hasAuthoritativeStoreAssignments: row.Restricted,
            storeAssigned: row.Assigned);
    }
}
