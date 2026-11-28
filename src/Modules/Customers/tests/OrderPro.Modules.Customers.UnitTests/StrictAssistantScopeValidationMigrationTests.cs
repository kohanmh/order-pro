



using OrderPro.Modules.Customers.Domain.Customers;
namespace OrderPro.Modules.Customers.UnitTests;

public sealed class StrictAssistantScopeValidationMigrationTests
{
    [Fact]
    public void ValidScopeReturnsResolvedPolicy() => Assert.True(Allowed());

    [Fact]
    public void AnonymousUserIsDenied() => Assert.False(Allowed(authenticated: false));

    [Fact]
    public void AuthenticatedOutsiderIsDenied() => Assert.False(Allowed(customerMember: false));

    [Fact]
    public void InactiveCustomerIsDenied() => Assert.False(Allowed(customerActive: false));

    [Fact]
    public void InactiveStoreIsDenied() => Assert.False(Allowed(storeActive: false));

    [Fact]
    public void StoreFromAnotherCustomerIsDenied() => Assert.False(Allowed(storeBelongsToCustomer: false));

    [Fact]
    public void UnassignedStoreIsDeniedWhenAssignmentsAreAuthoritative() =>
        Assert.False(Allowed(hasAssignments: true, storeAssigned: false));

    private static bool Allowed(
        bool authenticated = true,
        bool customerActive = true,
        bool customerMember = true,
        bool storeActive = true,
        bool storeBelongsToCustomer = true,
        bool hasAssignments = false,
        bool storeAssigned = true) =>
        AssistantScopePolicy.CanAccess(
            authenticated,
            customerActive,
            customerMember,
            storeActive,
            storeBelongsToCustomer,
            hasAssignments,
            storeAssigned);
}
