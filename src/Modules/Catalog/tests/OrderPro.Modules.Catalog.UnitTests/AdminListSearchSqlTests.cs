using OrderPro.Modules.Catalog.Application.Homepage.Queries.GetAdminHomepageSections;
using OrderPro.Modules.Catalog.Application.Products.Queries.Shared;
using OrderPro.Modules.Catalog.Application.Wishlist.Queries.GetAdminWishlistItems;

namespace OrderPro.Modules.Catalog.UnitTests;

public sealed class AdminListSearchSqlTests
{
    [Fact]
    public void Products_search_includes_brand_and_tax_rate_names()
    {
        Assert.Contains("brand.Name LIKE '%' + @Search + '%'", AdminProductListSql.Where, StringComparison.Ordinal);
        Assert.Contains("tax.Name LIKE '%' + @Search + '%'", AdminProductListSql.Where, StringComparison.Ordinal);
        Assert.Contains("p.Name LIKE '%' + @Search + '%'", AdminProductListSql.Where, StringComparison.Ordinal);
        Assert.Contains("@Search IS NULL", AdminProductListSql.Where, StringComparison.Ordinal);
    }

    [Fact]
    public void Wishlist_search_uses_identity_user_ids_before_paging()
    {
        string source = Source("Wishlist", "Queries", "GetAdminWishlistItems", "GetAdminWishlistItemsQueryHandler.cs");
        Assert.Contains(nameof(GetAdminWishlistItemsQuery.SearchTerm), PropertyNames<GetAdminWishlistItemsQuery>());
        Assert.Contains("SearchUserIdsAsync(search", source, StringComparison.Ordinal);
        Assert.Contains("@HasUserMatch = 1 AND w.UserId IN @UserIds", source, StringComparison.Ordinal);
        Assert.Contains("LOWER(p.Name) LIKE '%' + LOWER(@Search) + '%'", source, StringComparison.Ordinal);
        Assert.Contains("@UserId IS NULL OR w.UserId = @UserId", source, StringComparison.Ordinal);
        Assert.Contains("SELECT COUNT(*) {baseSql}", source, StringComparison.Ordinal);
        Assert.Contains("ORDER BY w.CreatedAtUtc DESC", source, StringComparison.Ordinal);
    }

    [Fact]
    public void Homepage_sections_search_title_and_display_type()
    {
        string source = Source("Homepage", "Queries", "GetAdminHomepageSections", "GetAdminHomepageSectionsQueryHandler.cs");
        Assert.Contains(nameof(GetAdminHomepageSectionsQuery.SearchTerm), PropertyNames<GetAdminHomepageSectionsQuery>());
        Assert.Contains("s.Title LIKE '%' + @Search + '%'", source, StringComparison.Ordinal);
        Assert.Contains("s.DisplayType LIKE '%' + @Search + '%'", source, StringComparison.Ordinal);
        Assert.Contains("SELECT COUNT(*) {baseSql}", source, StringComparison.Ordinal);
        Assert.Contains("ORDER BY s.SortOrder ASC, s.Title ASC, s.Id ASC", source, StringComparison.Ordinal);
    }

    private static IEnumerable<string> PropertyNames<T>() =>
        typeof(T).GetProperties().Select(property => property.Name);

    private static string Source(params string[] relativeParts)
    {
        DirectoryInfo? dir = new(AppContext.BaseDirectory);
        while (dir is not null)
        {
            string candidate = Path.Combine(
                [dir.FullName, "src", "Modules", "Catalog", "src", "OrderPro.Modules.Catalog.Application", .. relativeParts]);
            if (File.Exists(candidate))
            {
                return File.ReadAllText(candidate);
            }

            dir = dir.Parent;
        }

        throw new InvalidOperationException($"{relativeParts[^1]} not found from test output directory.");
    }
}
