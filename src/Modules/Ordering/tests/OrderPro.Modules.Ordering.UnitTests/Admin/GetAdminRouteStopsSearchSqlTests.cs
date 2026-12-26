using OrderPro.BuildingBlocks.Application.Pagination;
using OrderPro.Modules.Ordering.Application.Admin.Queries.RouteStops.GetAdminRouteStops;

namespace OrderPro.Modules.Ordering.UnitTests.Admin;

public sealed class GetAdminRouteStopsSearchSqlTests
{
    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    public void Null_empty_and_whitespace_search_normalize_to_no_filter(string? searchTerm)
    {
        (_, _, string term) = PagingNormalizer.Normalize(1, 25, searchTerm);
        Assert.Equal(string.Empty, term);
    }

    [Fact]
    public void Query_contract_exposes_SearchTerm()
    {
        Assert.Contains(
            nameof(GetAdminRouteStopsQuery.SearchTerm),
            typeof(GetAdminRouteStopsQuery).GetProperties().Select(property => property.Name));
    }

    [Fact]
    public void Count_and_page_share_search_with_route_filter_and_sort()
    {
        string source = HandlerSource();

        Assert.Contains("request.SearchTerm", source, StringComparison.Ordinal);
        Assert.Contains("PagingNormalizer.Normalize", source, StringComparison.Ordinal);
        Assert.Contains("@Search IS NULL", source, StringComparison.Ordinal);
        Assert.Contains("ISNULL(r.RouteNumber, N'') LIKE N'%' + @Search + N'%'", source, StringComparison.Ordinal);
        Assert.Contains("ISNULL(o.CustomerNameSnapshot, N'') LIKE N'%' + @Search + N'%'", source, StringComparison.Ordinal);
        Assert.Contains("CONVERT(nvarchar(64), s.Status) LIKE N'%' + @Search + N'%'", source, StringComparison.Ordinal);
        Assert.Contains("RouteStopStatusesMatching(search)", source, StringComparison.Ordinal);
        Assert.Contains("@HasStatusMatch = 1 AND s.Status IN @Statuses", source, StringComparison.Ordinal);
        Assert.Contains("ISNULL(s.RecipientName, N'') LIKE N'%' + @Search + N'%'", source, StringComparison.Ordinal);
        Assert.Contains("@RouteId IS NULL OR s.RouteId = @RouteId", source, StringComparison.Ordinal);
        Assert.Contains("SELECT COUNT(*) {baseSql}", source, StringComparison.Ordinal);
        Assert.Contains("ORDER BY ISNULL(CONVERT(datetime2, r.ServiceDate), '0001-01-01') DESC, s.Sequence, s.Id", source, StringComparison.Ordinal);
    }

    private static string HandlerSource() =>
        GetOrderMethodsSearchSqlTests.ReadHandler(
            "Admin",
            "Queries",
            "RouteStops",
            "GetAdminRouteStops",
            "GetAdminRouteStopsQueryHandler.cs");
}
