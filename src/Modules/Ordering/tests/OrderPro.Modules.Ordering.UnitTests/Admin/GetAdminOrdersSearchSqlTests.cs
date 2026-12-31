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

    private static string HandlerSource() =>
        OrderPro.Modules.Ordering.UnitTests.Admin.GetOrderMethodsSearchSqlTests.ReadHandler("Admin", "Queries", "Orders", "GetAdminOrders", "GetAdminOrdersQueryHandler.cs");
}
