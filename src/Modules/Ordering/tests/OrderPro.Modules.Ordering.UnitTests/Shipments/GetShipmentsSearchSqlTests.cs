using OrderPro.BuildingBlocks.Application.Pagination;
using OrderPro.Modules.Ordering.Application.Shipments.Queries.GetShipments;
using OrderPro.Modules.Ordering.UnitTests.Admin;

namespace OrderPro.Modules.Ordering.UnitTests.Shipments;

public sealed class GetShipmentsSearchSqlTests
{
    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    public void Null_empty_and_whitespace_search_normalize_to_no_filter(string? searchTerm)
    {
        (_, _, string term) = PagingNormalizer.Normalize(1, 1, searchTerm);
        Assert.Equal(string.Empty, term);
    }

    [Fact]
    public void Query_contract_exposes_SearchTerm()
    {
        Assert.Contains(
            nameof(GetShipmentsQuery.SearchTerm),
            typeof(GetShipmentsQuery).GetProperties().Select(property => property.Name));
    }

    [Fact]
    public void Handler_searches_number_warehouse_status_and_id_with_existing_filters()
    {
        string source = HandlerSource();

        Assert.Contains("request.SearchTerm", source, StringComparison.Ordinal);
        Assert.Contains("PagingNormalizer.Normalize", source, StringComparison.Ordinal);
        Assert.Contains("@Search IS NULL", source, StringComparison.Ordinal);
        Assert.Contains("ISNULL(s.ShipmentNumber, N'') LIKE N'%' + @Search + N'%'", source, StringComparison.Ordinal);
        Assert.Contains("ISNULL(s.WarehouseCode, N'') LIKE N'%' + @Search + N'%'", source, StringComparison.Ordinal);
        Assert.Contains("CONVERT(nvarchar(32), s.Status) LIKE N'%' + @Search + N'%'", source, StringComparison.Ordinal);
        Assert.Contains("ShipmentStatusesMatching(search)", source, StringComparison.Ordinal);
        Assert.Contains("@HasStatusMatch = 1 AND s.Status IN @Statuses", source, StringComparison.Ordinal);
        Assert.Contains("CONVERT(nvarchar(36), s.Id) LIKE N'%' + @Search + N'%'", source, StringComparison.Ordinal);
        Assert.Contains("@OrderId IS NULL OR s.OrderId = @OrderId", source, StringComparison.Ordinal);
        Assert.Contains("@Status IS NULL OR s.Status = @Status", source, StringComparison.Ordinal);
        Assert.Contains("ORDER BY s.CreatedAtUtc DESC, s.Id DESC", source, StringComparison.Ordinal);
    }

    private static string HandlerSource() =>
        GetOrderMethodsSearchSqlTests.ReadHandler(
            "Shipments",
            "Queries",
            "GetShipments",
            "GetShipmentsQueryHandler.cs");
}
