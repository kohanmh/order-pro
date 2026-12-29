namespace OrderPro.Modules.Ordering.UnitTests.Admin;

public sealed class GetAdminOrdersSearchSqlTests
{
    [Fact]
    public void Admin_orders_search_includes_vendor_snapshot_and_display_number()
    {
        string source = HandlerSource();

        Assert.Contains("o.VendorNameSnapshot LIKE N'%' + @Search + N'%'", source, StringComparison.Ordinal);
        Assert.Contains("N'ORD-' + CONVERT(char(8), o.CreatedAtUtc, 112)", source, StringComparison.Ordinal);
        Assert.Contains("@Search IS NULL", source, StringComparison.Ordinal);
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
                "Admin",
                "Queries",
                "Orders",
                "GetAdminOrders",
                "GetAdminOrdersQueryHandler.cs");
            if (File.Exists(candidate))
            {
                return File.ReadAllText(candidate);
            }

            dir = dir.Parent;
        }

        throw new InvalidOperationException("GetAdminOrdersQueryHandler.cs not found from test output directory.");
    }
}
