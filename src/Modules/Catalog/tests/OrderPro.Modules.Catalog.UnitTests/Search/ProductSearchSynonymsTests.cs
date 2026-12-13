using OrderPro.Modules.Catalog.Domain.Search;

namespace OrderPro.Modules.Catalog.UnitTests.Search;

public sealed class ProductSearchSynonymsTests
{
    [Theory]
    [InlineData("نوشابه مشکی بزرگ", "کولاخانواده")]
    [InlineData("نوشابه مشکی", "کولا")]
    [InlineData("رب یک‌کیلویی", "رب1کیلو")]
    [InlineData("روغن مایع", "روغن مایع")]
    public void Rewrite_applies_colloquial_aliases(string input, string expectedCollapsedOrOriginal)
    {
        string rewritten = ProductSearchSynonyms.Rewrite(input);
        string collapsed = PersianSearchNormalizer.NormalizeCollapsed(rewritten);
        string expected = PersianSearchNormalizer.NormalizeCollapsed(expectedCollapsedOrOriginal);
        Assert.Equal(expected, collapsed);
    }

    [Fact]
    public void Rewrite_preserves_exact_barcode_like_digits()
    {
        Assert.Equal("6260123456789", ProductSearchSynonyms.Rewrite("6260123456789"));
    }
}
