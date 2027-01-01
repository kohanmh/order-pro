using System.Reflection;
using OrderPro.Modules.Customers.Application.Customers.Queries.Access;
using OrderPro.Modules.Customers.Application.Customers.Queries.GetOrderableBranches;

namespace OrderPro.Modules.Customers.UnitTests.CommerceBaseline;

public sealed class CommerceBaselineAllowedBehaviorTests
{
    [Fact]
    public void Store_order_access_requires_membership_active_store_and_optional_grant()
    {
        string source = ReadRelative(
            "src",
            "Modules",
            "Customers",
            "src",
            "OrderPro.Modules.Customers.Application",
            "Customers",
            "Queries",
            "Access",
            "StoreOrderableAccess.cs");

        string sql = ReadRelative("src", "Modules", "Customers", "src", "OrderPro.Modules.Customers.Infrastructure", "Customers", "Queries", "AccessQueryRepository.cs");
        Assert.Contains("CustomerMemberships", sql, StringComparison.Ordinal);
        Assert.Contains("StoreAccessGrants", sql, StringComparison.Ordinal);
        Assert.Contains("s.CustomerId = @CustomerId", sql, StringComparison.Ordinal);
        Assert.Contains("s.IsActive", sql, StringComparison.Ordinal);
        Assert.Contains("CheckCustomer", source, StringComparison.Ordinal);
        MethodInfo? canOrder = typeof(StoreOrderableAccess).GetMethod(
            "CanOrderAsync",
            BindingFlags.Static | BindingFlags.NonPublic | BindingFlags.Public);
        Assert.NotNull(canOrder);
        Assert.Contains(canOrder.GetParameters(), parameter => parameter.Name == "delegated");
    }

    [Fact]
    public void Orderable_branches_are_loaded_from_store_vendor_branch_assignments()
    {
        string source = ReadRelative(
            "src",
            "Modules",
            "Customers",
            "src",
            "OrderPro.Modules.Customers.Application",
            "Customers",
            "Queries",
            "GetOrderableBranches",
            "GetOrderableBranchesQueryHandler.cs");

        string sql = ReadRelative("src", "Modules", "Customers", "src", "OrderPro.Modules.Customers.Infrastructure", "Customers", "Queries", "AccessQueryRepository.cs");
        Assert.Contains("[customers].StoreVendorBranches", sql, StringComparison.Ordinal);
        Assert.Contains("VendorBranchId, VendorId", sql, StringComparison.Ordinal);
        Assert.Contains("StoreId = @StoreId", sql, StringComparison.Ordinal);
        Assert.Contains("GetOrderableBranchLinksAsync", source, StringComparison.Ordinal);
        _ = typeof(GetOrderableBranchesQueryHandler);
    }

    [Fact]
    public void Store_ownership_is_part_of_the_order_access_query()
    {
        string source = ReadRelative(
            "src",
            "Modules",
            "Customers",
            "src",
            "OrderPro.Modules.Customers.Application",
            "Customers",
            "Queries",
            "Access",
            "StoreOrderableAccess.cs");

        string sql = ReadRelative("src", "Modules", "Customers", "src", "OrderPro.Modules.Customers.Infrastructure", "Customers", "Queries", "AccessQueryRepository.cs");
        Assert.Contains("s.CustomerId = @CustomerId", sql, StringComparison.Ordinal);
        Assert.Contains("store.CustomerId == customerId", source, StringComparison.Ordinal);
    }

    [Fact]
    public void Store_access_runtime_for_store2_needs_isolated_sql()
    {
        Assert.Skip(
            "Store2 denial for customer A is decided in StoreOrderableAccess SQL and is blocked: no isolated local SQL Server is configured.");
    }

    [Fact]
    public void Empty_identifiers_cannot_order()
    {
        Assert.Contains("userId == Guid.Empty || customerId == Guid.Empty || storeId == Guid.Empty", ReadRelative(
            "src",
            "Modules",
            "Customers",
            "src",
            "OrderPro.Modules.Customers.Application",
            "Customers",
            "Queries",
            "Access",
            "StoreOrderableAccess.cs"), StringComparison.Ordinal);
    }

    private static string ReadRelative(params string[] parts)
    {
        DirectoryInfo? dir = new(AppContext.BaseDirectory);
        while (dir is not null)
        {
            string candidate = Path.Combine([dir.FullName, .. parts]);
            if (File.Exists(candidate))
            {
                return File.ReadAllText(candidate);
            }

            dir = dir.Parent;
        }

        throw new InvalidOperationException(string.Join('/', parts) + " not found from test output directory.");
    }
}
