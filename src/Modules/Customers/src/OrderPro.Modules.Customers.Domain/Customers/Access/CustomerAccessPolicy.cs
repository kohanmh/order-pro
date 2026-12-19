namespace OrderPro.Modules.Customers.Domain.Customers;

public static class CustomerAccessPolicy
{
    public static bool CanAccessCustomer(bool isMember) => isMember;

    public static bool CanAccessFinancialScope(bool isMember) => isMember;

    public static bool CanAccessStore(bool isMember, Guid storeId, IReadOnlySet<Guid> explicitStoreGrants) =>
        isMember && (explicitStoreGrants.Count == 0 || explicitStoreGrants.Contains(storeId));

    public static bool CanManageFinancials(bool isMember, bool isCustomerAdmin) =>
        isMember && isCustomerAdmin;

    public static bool CanApproveOrders(bool isMember, bool isOrderApprover, bool isCustomerAdmin) =>
        isMember && (isOrderApprover || isCustomerAdmin);

    public static bool IsAudienceVisible(
        IReadOnlySet<Guid> targetCategories,
        IReadOnlySet<Guid>? customerCategories) =>
        targetCategories.Count == 0 ||
        customerCategories is not null && targetCategories.Overlaps(customerCategories);
}
