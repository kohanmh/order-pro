namespace OrderPro.Modules.Customers.Domain.Customers;

public sealed record CampaignStoreAudienceFact(
    Guid UserId,
    bool CustomerActive,
    bool StoreActive,
    bool StoreCategoryMatches,
    bool HasAnyStoreAssignment,
    bool HasMatchingStoreAssignment);

public sealed record CampaignCustomerAudienceFact(
    Guid UserId,
    bool CustomerActive,
    bool CategoryActive,
    bool CategoryMatches);

public static class CampaignStoreAudiencePolicy
{
    public static IReadOnlyCollection<Guid> SelectCustomers(IEnumerable<CampaignCustomerAudienceFact> facts) =>
        facts
            .Where(x => x.UserId != Guid.Empty && x.CustomerActive && x.CategoryActive && x.CategoryMatches)
            .Select(x => x.UserId)
            .Distinct()
            .Order()
            .ToArray();

    public static IReadOnlyCollection<Guid> Select(IEnumerable<CampaignStoreAudienceFact> facts) =>
        facts
            .Where(x => x.UserId != Guid.Empty
                        && x.CustomerActive
                        && x.StoreActive
                        && x.StoreCategoryMatches
                        && (x.HasMatchingStoreAssignment || !x.HasAnyStoreAssignment))
            .Select(x => x.UserId)
            .Distinct()
            .Order()
            .ToArray();
}
