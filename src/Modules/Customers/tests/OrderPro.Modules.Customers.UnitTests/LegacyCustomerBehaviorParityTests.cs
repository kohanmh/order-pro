



using OrderPro.Modules.Customers.Domain.Customers;
namespace OrderPro.Modules.Customers.UnitTests;

public sealed class LegacyCustomerBehaviorParityTests
{
    [Fact]
    public void ExplicitStoresNarrowMembershipAndNonMembersFailClosed()
    {
        var granted = Guid.NewGuid();
        var other = Guid.NewGuid();
        Assert.True(CustomerAccessPolicy.CanAccessStore(true, granted, new HashSet<Guid> { granted }));
        Assert.False(CustomerAccessPolicy.CanAccessStore(true, other, new HashSet<Guid> { granted }));
        Assert.True(CustomerAccessPolicy.CanAccessStore(true, other, new HashSet<Guid>()));
        Assert.False(CustomerAccessPolicy.CanAccessStore(false, granted, new HashSet<Guid> { granted }));
    }

    [Fact]
    public void OrderApprovalDoesNotImplyFinancialAdministration()
    {
        Assert.True(CustomerAccessPolicy.CanApproveOrders(true, true, false));
        Assert.False(CustomerAccessPolicy.CanManageFinancials(true, false));
        Assert.True(CustomerAccessPolicy.CanApproveOrders(true, false, true));
        Assert.True(CustomerAccessPolicy.CanManageFinancials(true, true));
    }

    [Fact]
    public void PublicAndCategoryTargetedAudiencesAreResolvedFailClosed()
    {
        var category = Guid.NewGuid();
        Assert.True(CustomerAccessPolicy.IsAudienceVisible(new HashSet<Guid>(), null));
        Assert.True(CustomerAccessPolicy.IsAudienceVisible(new HashSet<Guid> { category }, new HashSet<Guid> { category }));
        Assert.False(CustomerAccessPolicy.IsAudienceVisible(new HashSet<Guid> { category }, null));
    }
}
