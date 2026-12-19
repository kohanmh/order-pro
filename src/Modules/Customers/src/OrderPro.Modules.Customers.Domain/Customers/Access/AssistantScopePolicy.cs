namespace OrderPro.Modules.Customers.Domain.Customers;

public static class AssistantScopePolicy
{
    public static bool CanAccess(
        bool authenticated,
        bool customerActive,
        bool customerMember,
        bool storeActive,
        bool storeBelongsToCustomer,
        bool hasAuthoritativeStoreAssignments,
        bool storeAssigned) =>
        authenticated && customerActive && customerMember && storeActive && storeBelongsToCustomer &&
        (!hasAuthoritativeStoreAssignments || storeAssigned);
}
