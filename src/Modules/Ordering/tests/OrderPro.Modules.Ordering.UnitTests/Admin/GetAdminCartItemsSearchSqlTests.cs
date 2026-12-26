using OrderPro.BuildingBlocks.Application.Pagination;
using OrderPro.Modules.Ordering.Application.Admin.Queries.GetAdminCartItems;

namespace OrderPro.Modules.Ordering.UnitTests.Admin;

public sealed class GetAdminCartItemsSearchSqlTests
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
            nameof(GetAdminCartItemsQuery.SearchTerm),
            typeof(GetAdminCartItemsQuery).GetProperties().Select(property => property.Name));
    }

    [Fact]
    public void Handler_resolves_product_ids_before_paging()
    {
        string source = HandlerSource();

        Assert.Contains("request.SearchTerm", source, StringComparison.Ordinal);
        Assert.Contains("PagingNormalizer.Normalize", source, StringComparison.Ordinal);
        Assert.Contains("SearchProductIdsAsync(search", source, StringComparison.Ordinal);
    }

    [Fact]
    public void Count_and_page_share_search_with_cart_filter_and_sort()
    {
        string source = HandlerSource();

        Assert.Contains("@Search IS NULL", source, StringComparison.Ordinal);
        Assert.Contains("CONVERT(nvarchar(36), i.Id) LIKE N'%' + @Search + N'%'", source, StringComparison.Ordinal);
        Assert.Contains("CONVERT(nvarchar(36), i.ProductId) LIKE N'%' + @Search + N'%'", source, StringComparison.Ordinal);
        Assert.Contains("@HasProductMatch = 1 AND i.ProductId IN @ProductIds", source, StringComparison.Ordinal);
        Assert.Contains("@CartId IS NULL OR i.CartId = @CartId", source, StringComparison.Ordinal);
        Assert.Contains("SELECT COUNT(*) {baseSql}", source, StringComparison.Ordinal);
        Assert.Contains("ORDER BY i.Id DESC", source, StringComparison.Ordinal);
    }

    private static string HandlerSource() =>
        GetOrderMethodsSearchSqlTests.ReadHandler(
            "Admin",
            "Queries",
            "GetAdminCartItems",
            "GetAdminCartItemsQueryHandler.cs");
}
