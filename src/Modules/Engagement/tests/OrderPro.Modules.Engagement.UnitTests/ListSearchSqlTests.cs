using OrderPro.Modules.Engagement.Application.Banners.Queries.GetHomepageBanners;
using OrderPro.Modules.Engagement.Application.Promotions.Queries.GetMobilePromotionProducts;
using OrderPro.Modules.Engagement.Application.Promotions.Queries.GetMobilePromotions;

namespace OrderPro.Modules.Engagement.UnitTests;

public sealed class ListSearchSqlTests
{
    [Fact]
    public void Promotion_banner_and_mobile_lists_search_displayed_fields_with_paging()
    {
        Assert.Contains(nameof(GetHomepageBannersQuery.SearchTerm), PropertyNames<GetHomepageBannersQuery>());
        Assert.Contains(nameof(GetMobilePromotionsQuery.SearchTerm), PropertyNames<GetMobilePromotionsQuery>());
        Assert.Contains(nameof(GetMobilePromotionProductsQuery.SearchTerm), PropertyNames<GetMobilePromotionProductsQuery>());

        string banners = Source("Banners", "Queries", "GetHomepageBanners", "GetHomepageBannersQueryHandler.cs");
        string mobile = Source("Promotions", "Queries", "GetMobilePromotions", "GetMobilePromotionsQueryHandler.cs");
        string products = Source("Promotions", "Queries", "GetMobilePromotionProducts", "GetMobilePromotionProductsQueryHandler.cs");

        Assert.Contains("b.IsActive = 1", banners, StringComparison.Ordinal);
        Assert.Contains("LOWER(b.Title) LIKE N'%' + LOWER(@Search) + N'%'", banners, StringComparison.Ordinal);
        Assert.Contains("SELECT TOP (5)", banners, StringComparison.Ordinal);
        Assert.Contains("@Search IS NULL", banners, StringComparison.Ordinal);

        Assert.Contains("candidate.Scheme.Name.Contains(term", mobile, StringComparison.Ordinal);
        Assert.Contains("int totalCount = eligible.Count", mobile, StringComparison.Ordinal);
        Assert.Contains("eligible.Skip(offset).Take(pageSize)", mobile, StringComparison.Ordinal);

        Assert.Contains("name.Contains(term", products, StringComparison.Ordinal);
        Assert.Contains("ids.Length", products, StringComparison.Ordinal);
        Assert.Contains("ids.Skip(offset).Take(pageSize)", products, StringComparison.Ordinal);
        Assert.Contains("if (term.Length > 0 && ids.Length > 0)", products, StringComparison.Ordinal);
    }

    private static IEnumerable<string> PropertyNames<T>() =>
        typeof(T).GetProperties().Select(property => property.Name);

    private static string Source(params string[] relativeParts)
    {
        DirectoryInfo? dir = new(AppContext.BaseDirectory);
        while (dir is not null)
        {
            string candidate = Path.Combine(
                [dir.FullName, "src", "Modules", "Engagement", "src", "OrderPro.Modules.Engagement.Application", .. relativeParts]);
            if (File.Exists(candidate))
            {
                string source = File.ReadAllText(candidate);
                if (relativeParts[^1] == "GetHomepageBannersQueryHandler.cs")
                {
                    Assert.Contains("queries.GetHomepageAsync", source, StringComparison.Ordinal);
                    return source + File.ReadAllText(Path.Combine(dir.FullName, "src", "Modules", "Engagement", "src",
                        "OrderPro.Modules.Engagement.Infrastructure", "Banners", "Queries", "BannerQueryRepository.cs"));
                }
                return source;
            }

            dir = dir.Parent;
        }

        throw new InvalidOperationException($"{relativeParts[^1]} not found from test output directory.");
    }
}
