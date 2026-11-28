



using OrderPro.Modules.Customers.Domain.Customers;
using OrderPro.Modules.Customers.Domain.Customers.CustomerMemberships;
using OrderPro.Modules.Customers.Domain.Stores;
using OrderPro.Modules.Customers.Domain.Stores.StoreAccessGrants;
using OrderPro.Modules.Customers.Domain.Stores.StoreVendorBranches;
namespace OrderPro.Modules.Customers.UnitTests;

public sealed class AdministrationParityTests
{
    [Fact]
    public void CustomerAndStoreDoNotCarryTenantScope()
    {
        Assert.Null(typeof(Customer).GetProperty("TenantId"));
        Assert.Null(typeof(Store).GetProperty("TenantId"));
    }

    [Fact]
    public void VendorBranchMustBelongToVendor()
    {
        Assert.True(StoreVendorBranch.Create(
            Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid()).IsFailure);
    }

    [Fact]
    public void MembershipAndStoreGrantRequireCompleteScope()
    {
        var membership = CustomerMembership.Create(Guid.NewGuid(), Guid.NewGuid());
        var grant = StoreAccessGrant.Create(Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid());
        Assert.NotEqual(Guid.Empty, membership.UserId);
        Assert.NotEqual(Guid.Empty, grant.StoreId);
        Assert.Null(typeof(CustomerMembership).GetProperty("TenantId"));
        Assert.Null(typeof(StoreAccessGrant).GetProperty("TenantId"));
    }
}
