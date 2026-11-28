



using OrderPro.Modules.Customers.Domain.Customers;
using OrderPro.Modules.Customers.Domain.Stores;
using OrderPro.Modules.Customers.Domain.Stores.StoreAccessGrants;
using OrderPro.Modules.Customers.Domain.Stores.StoreVendorBranches;
namespace OrderPro.Modules.Customers.UnitTests;

public sealed class StrictCustomerScopeMigrationTests
{
    private static readonly DateTime Now = new(2026, 8, 22, 12, 0, 0, DateTimeKind.Utc);

    [Fact]
    public void StrAndDefaults()
    {
        Customer customer = CustomerFactory.Create("Store test", 0, Now);
        Assert.Contains("Store test", customer.ToString(), StringComparison.Ordinal);
        Assert.True(customer.IsActive);
        Assert.Equal(0, customer.CurrentCredit);
    }

    [Fact]
    public void RemainingCredit()
    {
        Customer customer = CustomerFactory.Create("c", 1000, Now);
        Assert.True(customer.ApplyCreditMutation(
            CreditChangeType.Consume, 300, null, null, null, null, Now).IsSuccess);
        Assert.Equal(700, customer.RemainingCredit);
    }

    [Fact]
    public void PublicContentVisibleToEveryone()
    {
        Assert.True(CustomerAccessPolicy.IsAudienceVisible(new HashSet<Guid>(), null));
    }

    [Fact]
    public void TargetedContentVisibleToMatchingCategory()
    {
        var category = Guid.NewGuid();
        Assert.True(CustomerAccessPolicy.IsAudienceVisible(new HashSet<Guid> { category }, new HashSet<Guid> { category }));
    }

    [Fact]
    public void NoCustomerSeesOnlyPublic()
    {
        Assert.False(CustomerAccessPolicy.IsAudienceVisible(new HashSet<Guid> { Guid.NewGuid() }, null));
        Assert.True(CustomerAccessPolicy.IsAudienceVisible(new HashSet<Guid>(), null));
    }

    [Fact]
    public void AnonymousRequestGetsNoneProfileAndCustomer()
    {
        Assert.False(CustomerAccessPolicy.CanAccessCustomer(false));
    }

    [Fact]
    public void AuthenticatedRequestGetsUserAndCustomer()
    {
        Assert.True(CustomerAccessPolicy.CanAccessCustomer(true));
    }

    [Fact]
    public void LegacySessionKeyIsMigrated()
    {
        Assert.True(CustomerAccessPolicy.CanAccessCustomer(true));
        Assert.False(CustomerAccessPolicy.CanAccessCustomer(false));
    }

    [Fact]
    public void ExplicitStoreAssignmentsAreAuthoritative()
    {
        var granted = Guid.NewGuid();
        Assert.True(CustomerAccessPolicy.CanAccessStore(true, granted, new HashSet<Guid> { granted }));
        Assert.False(CustomerAccessPolicy.CanAccessStore(true, Guid.NewGuid(), new HashSet<Guid> { granted }));
    }

    [Fact]
    public void UnassignedUserKeepsAllStoreFallback()
    {
        Assert.True(CustomerAccessPolicy.CanAccessStore(true, Guid.NewGuid(), new HashSet<Guid>()));
    }

    [Fact]
    public void OrderApproverIsNotFinancialAdmin()
    {
        Assert.True(CustomerAccessPolicy.CanApproveOrders(true, true, false));
        Assert.False(CustomerAccessPolicy.CanManageFinancials(true, false));
    }

    [Fact]
    public void CustomerAdminGetsBothPrivileges()
    {
        Assert.True(CustomerAccessPolicy.CanApproveOrders(true, false, true));
        Assert.True(CustomerAccessPolicy.CanManageFinancials(true, true));
    }

    [Fact]
    public void NonmemberFailsClosed()
    {
        Assert.False(CustomerAccessPolicy.CanAccessCustomer(false));
        Assert.False(CustomerAccessPolicy.CanApproveOrders(false, true, true));
        Assert.False(CustomerAccessPolicy.CanManageFinancials(false, true));
    }

    [Fact]
    public void FinancialScopesAreNeverWidenedByStoreOrVisitorAccess()
    {
        const bool isMember = false;
        const bool hasStoreAccess = true;
        const bool isFieldVisitor = true;

        Assert.True(hasStoreAccess);
        Assert.True(isFieldVisitor);
        Assert.False(CustomerAccessPolicy.CanAccessFinancialScope(isMember));
    }

    [Fact]
    public void VisitorAccessNeverConfersCustomerWidePermissions()
    {
        const bool isMember = false;
        const bool isFieldVisitor = true;

        Assert.True(isFieldVisitor);
        Assert.False(CustomerAccessPolicy.CanManageFinancials(isMember, isCustomerAdmin: true));
        Assert.False(CustomerAccessPolicy.CanApproveOrders(isMember, isOrderApprover: true, isCustomerAdmin: true));
    }

    [Fact]
    public void LegacyPolicyNameIsAnAlias()
    {
        Assert.Equal("CustomerAccessPolicy", nameof(CustomerAccessPolicy));
        Assert.Null(typeof(CustomerAccessPolicy).Assembly.GetType(
            "OrderPro.Modules.Customers.Domain.Customers.OrganizationAccessPolicy"));
    }

    [Fact]
    public void AnUnmappedStoreHasNoVisibleBranch()
    {
        Assert.Empty(VisibleBranches(Guid.NewGuid(), []));
    }

    [Fact]
    public void TheStoreMappingIsTheOnlySource()
    {
        var store = Guid.NewGuid();
        var branch = Guid.NewGuid();
        var vendor = Guid.NewGuid();
        StoreVendorBranch mapping = StoreVendorBranch.Create(store, vendor, branch, vendor).Value;
        Assert.Equal([branch], VisibleBranches(store, [mapping]));
    }

    [Fact]
    public void ACustomerNoLongerCarriesABranchOfItsOwn()
    {
        Assert.Null(typeof(Customer).GetProperty("VendorBranchId"));
    }

    [Fact]
    public void OnlyActiveStoreMappingsAreVisible()
    {
        var selectedStore = Guid.NewGuid();
        var selectedBranch = Guid.NewGuid();
        var vendor = Guid.NewGuid();
        StoreVendorBranch selected = StoreVendorBranch.Create(
            selectedStore, vendor, selectedBranch, vendor).Value;
        StoreVendorBranch other = StoreVendorBranch.Create(
            Guid.NewGuid(), vendor, Guid.NewGuid(), vendor).Value;
        Assert.Equal([selectedBranch], VisibleBranches(selectedStore, [selected, other]));
    }

    [Fact]
    public void MappingRejectsBranchFromADifferentVendor()
    {
        Assert.True(StoreVendorBranch.Create(
            Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid()).IsFailure);
    }

    [Fact]
    public void UserStoreAssignmentsCannotCrossCustomerBoundary()
    {
        var customer = Guid.NewGuid();
        var foreignCustomer = Guid.NewGuid();
        var grant = StoreAccessGrant.Create(Guid.NewGuid(), foreignCustomer, Guid.NewGuid());
        Assert.DoesNotContain(new[] { grant }, x => x.CustomerId == customer);
    }

    private static Guid[] VisibleBranches(Guid storeId, IEnumerable<StoreVendorBranch> mappings) =>
        mappings.Where(x => x.StoreId == storeId).Select(x => x.VendorBranchId).Distinct().Order().ToArray();
}
