using OrderPro.Modules.Engagement.Domain.Banners;
using OrderPro.BuildingBlocks.Domain;

namespace OrderPro.Modules.Engagement.UnitTests.Banners;

public sealed class BannerTests
{
    private static readonly DateTime Now = new(2026, 11, 17, 8, 0, 0, DateTimeKind.Utc);

    [Fact]
    public void Create_adds_distinct_customer_and_category_targets()
    {
        var customerId = Guid.NewGuid();
        var categoryId = Guid.NewGuid();

        Result<Banner> result = Banner.Create(
            "Banner",
            "banners/banner.png",
            "/products",
            1,
            null,
            null,
            Now,
            [customerId, customerId],
            [categoryId, categoryId]);

        Assert.True(result.IsSuccess);
        Assert.Equal(customerId, Assert.Single(result.Value.Customers).CustomerId);
        Assert.Equal(categoryId, Assert.Single(result.Value.CustomerCategories).CustomerCategoryId);
    }

    [Fact]
    public void Configure_replaces_existing_audience_targets()
    {
        var oldCustomerId = Guid.NewGuid();
        var newCustomerId = Guid.NewGuid();
        Banner banner = Banner.Create(
            "Banner",
            "banners/banner.png",
            "/products",
            1,
            null,
            null,
            Now,
            [oldCustomerId],
            []).Value;

        Result result = banner.Configure(
            "Banner",
            "banners/banner.png",
            "/products",
            1,
            null,
            null,
            true,
            Now.AddMinutes(1),
            [newCustomerId],
            []);

        Assert.True(result.IsSuccess);
        Assert.Equal(newCustomerId, Assert.Single(banner.Customers).CustomerId);
        Assert.Empty(banner.CustomerCategories);
    }
}
