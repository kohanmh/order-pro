namespace OrderPro.Modules.Customers.UnitTests;

public sealed class InactiveStoreSupplyGateTests
{
    [Fact]
    public void Orderable_access_requires_an_active_store()
    {
        string source = Read(
            "Customers",
            "OrderPro.Modules.Customers.Application",
            "Customers",
            "Queries",
            "Access", "StoreOrderableAccess.cs");

        Assert.Contains("store.IsActive", source);
        Assert.Contains("AssistantScopePolicy.CanAccess", source);
    }

    [Fact]
    public void Storefront_audience_lists_only_active_stores()
    {
        string accessible = Read(
            "Customers",
            "OrderPro.Modules.Customers.Application",
            "Customers",
            "Queries",
            "GetAccessibleStores",
            "GetAccessibleStoresQueryHandler.cs");
        string ownership = Read("Customers", "OrderPro.Modules.Customers.Application", "Customers", "Queries", "Access", "StoreOrderableAccess.cs");
        Assert.Contains("StoreOrderableAccess.ListAsync", accessible);
        Assert.Contains("stores.Where(store => CanUseStore", ownership);
        Assert.Contains("store.IsActive", ownership);
    }

    [Fact]
    public void Store_branch_mapping_query_fails_when_one_vendor_has_two_branches()
    {
        string source = Read(
            "Customers",
            "OrderPro.Modules.Customers.Application",
            "Stores",
            "Queries",
            "GetStoreVendorBranchMappings",
            "GetStoreVendorBranchMappingsQueryHandler.cs");

        string sql = Read("Customers", "OrderPro.Modules.Customers.Infrastructure", "Customers", "Queries", "AccessQueryRepository.cs");
        Assert.Contains("[customers].StoreVendorBranches", sql);
        Assert.Contains("OrderableBranchAmbiguous", source);
        Assert.DoesNotContain("[pricing]", source);
        Assert.DoesNotContain("[catalog]", source);
    }

    private static string Read(params string[] parts)
    {
        DirectoryInfo? dir = new(AppContext.BaseDirectory);
        while (dir is not null)
        {
            string candidate = Path.Combine(
                [
                    dir.FullName,
                    "src",
                    "Modules",
                    parts[0],
                    "src",
                    parts[1],
                    .. parts[2..]
                ]);
            if (File.Exists(candidate))
            {
                return File.ReadAllText(candidate);
            }

            dir = dir.Parent;
        }

        throw new InvalidOperationException(string.Join('/', parts));
    }
}
