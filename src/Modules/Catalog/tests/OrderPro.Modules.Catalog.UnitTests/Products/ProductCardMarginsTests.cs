
using OrderPro.Modules.Catalog.Domain.Products;
namespace OrderPro.Modules.Catalog.UnitTests.Products;

public sealed class ProductCardMarginsTests
{
    [Fact]
    public void Current_percent_from_tax_inclusive_list_and_final()
    {
        Assert.Equal(11m, ProductCardMargins.CurrentPercent(8_000_000m, 7_120_000m));
        Assert.Equal(9m, ProductCardMargins.CurrentPercent(8_000_000m, 7_250_000m));
        Assert.Equal(0m, ProductCardMargins.CurrentPercent(8_000_000m, 8_000_000m));
    }

    [Fact]
    public void Max_is_at_least_scheme_and_current()
    {
        Assert.Equal(11m, ProductCardMargins.MaxPercent(11m, 9m));
        Assert.Equal(11m, ProductCardMargins.MaxPercent(11m, 11m));
        Assert.Equal(12m, ProductCardMargins.MaxPercent(10m, 12m));
    }

    [Fact]
    public void Current_is_independent_of_scheme_max_when_ceiling_binds()
    {
        // Scheme still 11%; realized list→final is 9%.
        Assert.Equal(9m, ProductCardMargins.CurrentPercent(8_000_000m, 7_280_000m));
        Assert.Equal(11m, ProductCardMargins.MaxPercent(11m, 9m));
    }
}
