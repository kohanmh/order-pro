using OrderPro.Modules.Catalog.Application.Categories.Queries.GetAllCategories;
using OrderPro.Modules.Catalog.Application.Homepage.Queries.GetAdminHomepageSections;
using OrderPro.Modules.Catalog.Application.TaxRates.Queries.GetAllTaxRates;
using OrderPro.Modules.Catalog.Application.Products.Queries.Shared;
using OrderPro.Modules.Catalog.Application.Wishlist.Queries.GetAdminWishlistItems;
using OrderPro.Modules.Catalog.Application.Wishlist.Queries.GetWishlist;

namespace OrderPro.Modules.Catalog.UnitTests;

public sealed class AdminListSearchSqlTests
{
    [Fact]
    public void Products_search_includes_brand_and_tax_rate_names()
    {
        string sql = Source("..", "OrderPro.Modules.Catalog.Infrastructure", "Products", "Queries", "AdminProductListSql.cs");
        Assert.Contains("brand.Name LIKE '%' + @Search + '%'", sql, StringComparison.Ordinal);
        Assert.Contains("tax.Name LIKE '%' + @Search + '%'", sql, StringComparison.Ordinal);
        Assert.Contains("p.Name LIKE '%' + @Search + '%'", sql, StringComparison.Ordinal);
        Assert.Contains("@Search IS NULL", sql, StringComparison.Ordinal);
    }

    [Fact]
    public void Wishlist_search_uses_identity_user_ids_before_paging()
    {
        string source = Source("..", "OrderPro.Modules.Catalog.Infrastructure", "Wishlist", "Queries", "WishlistQueryRepository.cs");
        Assert.Contains(nameof(GetAdminWishlistItemsQuery.SearchTerm), PropertyNames<GetAdminWishlistItemsQuery>());
        Assert.Contains("SearchUserIdsAsync(search",
            Source("Wishlist", "Queries", "GetAdminWishlistItems", "GetAdminWishlistItemsQueryHandler.cs"), StringComparison.Ordinal);
        Assert.Contains("@HasUserMatch = 1 AND w.UserId IN @UserIds", source, StringComparison.Ordinal);
        Assert.Contains("LOWER(p.Name) LIKE '%' + LOWER(@Search) + '%'", source, StringComparison.Ordinal);
        Assert.Contains("@UserId IS NULL OR w.UserId = @UserId", source, StringComparison.Ordinal);
        Assert.Contains("SELECT COUNT(*) {baseSql}", source, StringComparison.Ordinal);
        Assert.Contains("ORDER BY w.CreatedAtUtc DESC", source, StringComparison.Ordinal);
    }

    [Fact]
    public void Product_id_search_can_include_inactive_products_for_admin_lists()
    {
        string handler = Source("Products", "Queries", "SearchProductIds", "SearchProductIdsQueryHandler.cs");
        Assert.Contains("request.IncludeInactive", handler, StringComparison.Ordinal);
        Assert.DoesNotContain("IDbConnectionFactory", handler, StringComparison.Ordinal);
        string source = Source("..", "OrderPro.Modules.Catalog.Infrastructure", "Products", "Queries", "ProductIdSearchRepository.cs");
        Assert.Contains("(@IncludeInactive = 1 OR p.[IsActive] = 1)", source, StringComparison.Ordinal);
        Assert.Contains("IncludeInactive = includeInactive ? 1 : 0", source, StringComparison.Ordinal);
        Assert.Contains("SELECT TOP (200) p.[Id]", source, StringComparison.Ordinal);
    }

    [Fact]
    public void Homepage_sections_search_title_and_display_type()
    {
        string source = Source("..", "OrderPro.Modules.Catalog.Infrastructure", "Homepage", "Queries", "HomepageQueryRepository.cs");
        Assert.Contains(nameof(GetAdminHomepageSectionsQuery.SearchTerm), PropertyNames<GetAdminHomepageSectionsQuery>());
        Assert.Contains("s.Title LIKE '%' + @Search + '%'", source, StringComparison.Ordinal);
        Assert.Contains("s.DisplayType LIKE '%' + @Search + '%'", source, StringComparison.Ordinal);
        Assert.Contains("SELECT COUNT(*) {baseSql}", source, StringComparison.Ordinal);
        Assert.Contains("ORDER BY s.SortOrder ASC, s.Title ASC, s.Id ASC", source, StringComparison.Ordinal);
    }

    [Fact]
    public void Category_and_tax_rate_lookups_search_displayed_fields_and_keep_filters()
    {
        string categories = Source("..", "OrderPro.Modules.Catalog.Infrastructure", "Categories", "Queries", "CategoryQueryRepository.cs");
        string taxRates = Source("..", "OrderPro.Modules.Catalog.Infrastructure", "TaxRates", "Queries", "TaxRateQueryRepository.cs");
        Assert.Contains(nameof(GetAllCategoriesQuery.SearchTerm), PropertyNames<GetAllCategoriesQuery>());
        Assert.Contains(nameof(GetAllTaxRatesQuery.SearchTerm), PropertyNames<GetAllTaxRatesQuery>());
        Assert.Contains("@ParentId IS NULL AND c.[ParentId] IS NULL", categories, StringComparison.Ordinal);
        Assert.Contains("LOWER(c.[Name]) LIKE N'%' + LOWER(@Search) + N'%'", categories, StringComparison.Ordinal);
        Assert.Contains("LOWER(c.[Slug]) LIKE N'%' + LOWER(@Search) + N'%'", categories, StringComparison.Ordinal);
        Assert.Contains("@Search IS NULL", categories, StringComparison.Ordinal);
        Assert.Contains("LOWER(t.[Name]) LIKE N'%' + LOWER(@Search) + N'%'", taxRates, StringComparison.Ordinal);
        Assert.Contains("t.[IsActive] = 1", taxRates, StringComparison.Ordinal);
    }

    [Fact]
    public void Wishlist_searches_card_fields_before_the_result_limit()
    {
        string wishlist = Source("Wishlist", "Queries", "GetWishlist", "GetWishlistQueryHandler.cs");
        Assert.Contains(nameof(GetWishlistQuery.SearchTerm), PropertyNames<GetWishlistQuery>());
        Assert.Contains("item.Name.Contains(term", wishlist, StringComparison.Ordinal);
        Assert.Contains("item.Sku.Contains(term", wishlist, StringComparison.Ordinal);
        Assert.Contains("item.Barcode.Contains(term", wishlist, StringComparison.Ordinal);
        Assert.Contains("item.Brand?.Name.Contains(term", wishlist, StringComparison.Ordinal);
        Assert.Contains("category.Name.Contains(term", wishlist, StringComparison.Ordinal);
        Assert.Contains("term.Length == 0", wishlist, StringComparison.Ordinal);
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
