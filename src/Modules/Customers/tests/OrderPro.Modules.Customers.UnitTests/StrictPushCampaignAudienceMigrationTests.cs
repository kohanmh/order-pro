



using OrderPro.Modules.Customers.Domain.Customers;
namespace OrderPro.Modules.Customers.UnitTests;

public sealed class StrictPushCampaignAudienceMigrationTests
{
    private static CampaignStoreAudienceFact Fact(
        Guid user,
        bool activeCustomer = true,
        bool activeStore = true,
        bool match = true,
        bool any = false,
        bool explicitMatch = false) =>
        new(user, activeCustomer, activeStore, match, any, explicitMatch);

    [Fact]
    public void TestStoreGroupHonoursExplicitStoreAssignments()
    {
        var user = Guid.NewGuid();
        Assert.Contains(user, CampaignStoreAudiencePolicy.Select([Fact(user, any: true, explicitMatch: true)]));
    }

    [Fact]
    public void TestCustomerGroupTargetsOnlyActiveUsersOfActiveMatchingCustomers()
    {
        var user = Guid.NewGuid();
        IReadOnlyCollection<Guid> selected = CampaignStoreAudiencePolicy.SelectCustomers(
            [new(user, true, true, true), new(Guid.NewGuid(), false, true, true)]);
        Assert.Equal(user, Assert.Single(selected));
    }

    [Fact]
    public void TestStoreGroupUsesCustomerStoresWhenUserHasNoAssignment()
    {
        var user = Guid.NewGuid();
        Assert.Contains(user, CampaignStoreAudiencePolicy.Select([Fact(user)]));
    }

    [Fact]
    public void TestStoreAssignmentCannotReviveAnInactiveCustomer()
    {
        var user = Guid.NewGuid();
        Assert.DoesNotContain(
            user,
            CampaignStoreAudiencePolicy.Select([Fact(user, activeCustomer: false, any: true, explicitMatch: true)]));
    }

    [Fact]
    public void TestInactiveAndCrossTenantAssignmentsFailClosed()
    {
        var user = Guid.NewGuid();
        Assert.Empty(CampaignStoreAudiencePolicy.Select(
        [
            Fact(user, activeStore: false, any: true, explicitMatch: true),
            Fact(Guid.Empty)
        ]));
    }

    [Fact]
    public void TestNonMatchingExplicitAssignmentDisablesFallback()
    {
        var user = Guid.NewGuid();
        Assert.DoesNotContain(user, CampaignStoreAudiencePolicy.Select([Fact(user, any: true, explicitMatch: false)]));
    }

    [Fact]
    public void TestMixedAudienceIsAnOrUnionWithoutDuplicateUsers()
    {
        var user = Guid.NewGuid();
        IReadOnlyCollection<Guid> stores = CampaignStoreAudiencePolicy.Select([Fact(user), Fact(user)]);
        Assert.Equal(user, Assert.Single(stores));
    }
}
