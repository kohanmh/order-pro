namespace OrderPro.Modules.Ordering.UnitTests.VendorOrders;

public sealed class GetVendorOrdersSearchSqlTests
{
    [Fact]
    public void Vendor_orders_list_applies_searchTerm_to_local_snapshots_and_ids()
    {
        string source = HandlerSource();

        Assert.Contains("request.SearchTerm", source, StringComparison.Ordinal);
        Assert.Contains("o.CustomerNameSnapshot LIKE N'%' + @Search + N'%'", source, StringComparison.Ordinal);
        Assert.Contains("o.StoreNameSnapshot LIKE N'%' + @Search + N'%'", source, StringComparison.Ordinal);
        Assert.Contains("o.VendorNameSnapshot LIKE N'%' + @Search + N'%'", source, StringComparison.Ordinal);
        Assert.Contains("CONVERT(nvarchar(36), v.OrderId) LIKE N'%' + @Search + N'%'", source, StringComparison.Ordinal);
        Assert.Contains("@Search IS NULL", source, StringComparison.Ordinal);
        Assert.Contains("SearchVendorBranchIdsAsync(search", source, StringComparison.Ordinal);
        Assert.Contains("@HasBranchMatch = 1 AND v.VendorBranchId IN @BranchIds", source, StringComparison.Ordinal);
        Assert.Contains("SELECT COUNT(*) {baseSql}", source, StringComparison.Ordinal);
        Assert.Contains("VendorOrderStatusesMatching(search)", source, StringComparison.Ordinal);
        Assert.Contains("@HasStatusMatch = 1 AND v.Status IN @Statuses", source, StringComparison.Ordinal);
        Assert.Contains("@Status IS NULL OR v.Status = @Status", source, StringComparison.Ordinal);
        Assert.Contains("OFFSET @Offset ROWS", source, StringComparison.Ordinal);
    }

    [Fact]
    public void Query_contract_exposes_SearchTerm()
    {
        Assert.Contains(
            nameof(OrderPro.Modules.Ordering.Application.VendorOrders.Queries.GetVendorOrders.GetVendorOrdersQuery.SearchTerm),
            typeof(OrderPro.Modules.Ordering.Application.VendorOrders.Queries.GetVendorOrders.GetVendorOrdersQuery)
                .GetProperties()
                .Select(property => property.Name));
    }

    private static string HandlerSource()
    {
        DirectoryInfo? dir = new(AppContext.BaseDirectory);
        while (dir is not null)
        {
            string candidate = Path.Combine(
                dir.FullName,
                "src",
                "Modules",
                "Ordering",
                "src",
                "OrderPro.Modules.Ordering.Application",
                "VendorOrders",
                "Queries",
                "GetVendorOrders",
                "GetVendorOrdersQueryHandler.cs");
            if (File.Exists(candidate))
            {
                return File.ReadAllText(candidate);
            }

            dir = dir.Parent;
        }

        throw new InvalidOperationException("GetVendorOrdersQueryHandler.cs not found from test output directory.");
    }
}
