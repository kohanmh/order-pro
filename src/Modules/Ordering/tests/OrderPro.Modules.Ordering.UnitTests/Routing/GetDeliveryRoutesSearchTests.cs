using OrderPro.BuildingBlocks.Application.Pagination;
using OrderPro.Modules.Ordering.Application.Routing.Queries.GetDeliveryRoutes;
using OrderPro.Modules.Ordering.UnitTests.Admin;

namespace OrderPro.Modules.Ordering.UnitTests.Routing;

public sealed class GetDeliveryRoutesSearchTests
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
            nameof(GetDeliveryRoutesQuery.SearchTerm),
            typeof(GetDeliveryRoutesQuery).GetProperties().Select(property => property.Name));
    }

    [Fact]
    public void Route_search_matches_displayed_fields_after_party_name_lookup()
    {
        string source = HandlerSource();

        Assert.Contains("request.SearchTerm", source, StringComparison.Ordinal);
        Assert.Contains("PagingNormalizer.Normalize(1, 1, request.SearchTerm)", source, StringComparison.Ordinal);
        Assert.Contains("WithPartyNamesAsync", source, StringComparison.Ordinal);
        Assert.Contains("route.RouteNumber.Contains(searchTerm, StringComparison.OrdinalIgnoreCase)", source, StringComparison.Ordinal);
        Assert.Contains("route.VendorBranch.Name.Contains(searchTerm, StringComparison.OrdinalIgnoreCase)", source, StringComparison.Ordinal);
        Assert.Contains("route.Driver.Name.Contains(searchTerm, StringComparison.OrdinalIgnoreCase)", source, StringComparison.Ordinal);
        Assert.Contains("route.VehicleNumber.Contains(searchTerm, StringComparison.OrdinalIgnoreCase)", source, StringComparison.Ordinal);
        Assert.Contains("route.Status.Contains(searchTerm, StringComparison.OrdinalIgnoreCase)", source, StringComparison.Ordinal);
        Assert.Contains("route.Id.ToString().Contains(searchTerm, StringComparison.OrdinalIgnoreCase)", source, StringComparison.Ordinal);
        Assert.Contains("request.ServiceDate", source, StringComparison.Ordinal);
        Assert.Contains("request.DriverId", source, StringComparison.Ordinal);
        Assert.Contains("request.Status", source, StringComparison.Ordinal);
    }

    private static string HandlerSource() =>
        GetOrderMethodsSearchSqlTests.ReadHandler(
            "Routing",
            "Queries",
            "GetDeliveryRoutes",
            "GetDeliveryRoutesQueryHandler.cs");
}
