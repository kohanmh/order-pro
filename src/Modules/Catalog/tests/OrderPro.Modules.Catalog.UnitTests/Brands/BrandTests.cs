
using OrderPro.Modules.Catalog.Domain.Brands;
namespace OrderPro.Modules.Catalog.UnitTests.Brands;

public sealed class BrandTests
{
    [Fact]
    public void Create_normalizes_slug_and_search_name()
    {
        var now = new DateTime(2026, 9, 30, 8, 0, 0, DateTimeKind.Utc);
        var brand = Brand.Create(" Nestle ", "NESTLE", now);

        Assert.Equal("Nestle", brand.Name);
        Assert.Equal("nestle", brand.Slug);
        Assert.True(brand.IsActive);

        brand.Archive();
        Assert.False(brand.IsActive);
    }
}
