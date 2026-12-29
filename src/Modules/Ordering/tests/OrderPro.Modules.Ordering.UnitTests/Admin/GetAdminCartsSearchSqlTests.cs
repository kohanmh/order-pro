using OrderPro.BuildingBlocks.Application.Pagination;
using OrderPro.Modules.Ordering.Application.Admin.Queries.GetAdminCarts;

namespace OrderPro.Modules.Ordering.UnitTests.Admin;

public sealed class GetAdminCartsSearchSqlTests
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
            nameof(GetAdminCartsQuery.SearchTerm),
            typeof(GetAdminCartsQuery).GetProperties().Select(property => property.Name));
    }

    [Fact]
    public void Handler_normalizes_search_and_resolves_displayed_party_ids()
    {
        string source = HandlerSource();

        Assert.Contains("request.SearchTerm", source, StringComparison.Ordinal);
        Assert.Contains("PagingNormalizer.Normalize", source, StringComparison.Ordinal);
        Assert.Contains("SearchUserIdsAsync(search", source, StringComparison.Ordinal);
        Assert.Contains("SearchCustomerIdsAsync(search", source, StringComparison.Ordinal);
        Assert.Contains("SearchStoreIdsAsync(search", source, StringComparison.Ordinal);
    }

    [Fact]
    public void Count_and_page_share_search_with_existing_filters_and_sort()
    {
        string source = HandlerSource();

        Assert.Contains("@Search IS NULL", source, StringComparison.Ordinal);
        Assert.Contains("LOWER(ISNULL(c.CouponCodes, N'')) LIKE N'%' + LOWER(@Search) + N'%'", source, StringComparison.Ordinal);
        Assert.Contains("@HasUserMatch = 1 AND c.UserId IN @UserIds", source, StringComparison.Ordinal);
        Assert.Contains("@HasCustomerMatch = 1 AND c.CustomerId IN @CustomerIds", source, StringComparison.Ordinal);
        Assert.Contains("@HasStoreMatch = 1 AND c.StoreId IN @StoreIds", source, StringComparison.Ordinal);
        Assert.Contains("@CustomerId IS NULL OR c.CustomerId = @CustomerId", source, StringComparison.Ordinal);
        Assert.Contains("@OccupiedOnly = 0", source, StringComparison.Ordinal);
        Assert.Contains("@EmptyOnly = 0", source, StringComparison.Ordinal);
        Assert.Contains("SELECT COUNT(*) {baseSql}", source, StringComparison.Ordinal);
        Assert.Contains("ORDER BY c.[UpdatedAtUtc] DESC, c.[Id] DESC", source, StringComparison.Ordinal);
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
                "Carts",
                "GetAdminCarts",
                "GetAdminCartsQueryHandler.cs");
            if (File.Exists(candidate))
            {
                return File.ReadAllText(candidate);
            }

            dir = dir.Parent;
        }

        throw new InvalidOperationException("GetAdminCartsQueryHandler.cs not found from test output directory.");
    }
}
