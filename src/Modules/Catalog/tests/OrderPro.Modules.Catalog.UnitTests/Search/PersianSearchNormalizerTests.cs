using OrderPro.Modules.Catalog.Domain.Search;

namespace OrderPro.Modules.Catalog.UnitTests.Search;

public sealed class PersianSearchNormalizerTests
{
    [Fact]
    public void Collapses_arabic_letters_digits_and_whitespace()
    {
        Assert.Equal("شیر", PersianSearchNormalizer.NormalizeCollapsed("ش\u064Aر"));
        Assert.Equal("کاکاو", PersianSearchNormalizer.NormalizeCollapsed("\u0643ا\u0643او"));
        Assert.Equal("12", PersianSearchNormalizer.NormalizeCollapsed(" ۱۲ "));
        Assert.Equal(string.Empty, PersianSearchNormalizer.NormalizeCollapsed("   "));
    }
}
