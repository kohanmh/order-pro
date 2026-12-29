using OrderPro.Modules.Engagement.Application.Discounts.Queries.QuoteDiscounts;
using OrderPro.Modules.Engagement.Application.Discounts.Shared;
using OrderPro.Modules.Engagement.Domain.Discounts;

namespace OrderPro.Modules.Engagement.UnitTests.Discounts;

public sealed class DiscountQuoteSizeGuardTests
{
    [Fact]
    public void One_hundred_one_alternatives_fail_with_too_many_alternatives()
    {
        DiscountQuoteAlternative[] alternatives =
        [
            .. Enumerable.Range(0, 101).Select(_ => Alternative())
        ];

        Assert.Equal(
            DiscountQuoteSizeReasons.TooManyAlternatives,
            DiscountQuoteSizeGuard.ValidateAlternatives(alternatives));
        Assert.Equal(100, DiscountQuoteLimits.MaxAlternatives);
    }

    [Fact]
    public void Empty_alternatives_fail_with_empty_alternatives()
    {
        Assert.Equal(
            DiscountQuoteSizeReasons.EmptyAlternatives,
            DiscountQuoteSizeGuard.ValidateAlternatives([]));
    }

    [Fact]
    public void Empty_key_fails_with_empty_alternative_key()
    {
        Assert.Equal(
            DiscountQuoteSizeReasons.EmptyAlternativeKey,
            DiscountQuoteSizeGuard.ValidateAlternatives([Alternative(Guid.Empty)]));
    }

    [Fact]
    public void Duplicate_keys_fail_with_duplicate_alternative_key()
    {
        var key = Guid.NewGuid();
        Assert.Equal(
            DiscountQuoteSizeReasons.DuplicateAlternativeKey,
            DiscountQuoteSizeGuard.ValidateAlternatives([Alternative(key), Alternative(key)]));
    }

    [Fact]
    public void Empty_lines_fail_with_empty_lines()
    {
        Assert.Equal(
            DiscountQuoteSizeReasons.EmptyLines,
            DiscountQuoteSizeGuard.ValidateQuote(Quote(lines: [])));
    }

    [Fact]
    public void More_than_five_hundred_lines_fail_with_too_many_lines()
    {
        QuoteDiscountLine[] lines =
        [
            .. Enumerable.Range(0, 501).Select(_ => Line())
        ];
        Assert.Equal(
            DiscountQuoteSizeReasons.TooManyLines,
            DiscountQuoteSizeGuard.ValidateQuote(Quote(lines)));
    }

    [Fact]
    public void More_than_twenty_coupons_fail_with_too_many_coupons()
    {
        string[] coupons = [.. Enumerable.Range(0, 21).Select(index => $"C{index}")];
        Assert.Equal(
            DiscountQuoteSizeReasons.TooManyCoupons,
            DiscountQuoteSizeGuard.ValidateQuote(Quote([Line()], coupons)));
    }

    [Fact]
    public void One_hundred_valid_alternatives_pass()
    {
        DiscountQuoteAlternative[] alternatives =
        [
            .. Enumerable.Range(0, 100).Select(_ => Alternative())
        ];
        Assert.Null(DiscountQuoteSizeGuard.ValidateAlternatives(alternatives));
    }

    private static DiscountQuoteAlternative Alternative(Guid? key = null) =>
        new(key ?? Guid.NewGuid(), Quote([Line()]));

    private static QuoteDiscountsInput Quote(
        IReadOnlyList<QuoteDiscountLine>? lines = null,
        IReadOnlyList<string>? coupons = null) =>
        new(Guid.NewGuid(), [], [], null, coupons ?? [], lines ?? [Line()]);

    private static QuoteDiscountLine Line() =>
        new(Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid(), 1, 10_000, 1, []);
}
