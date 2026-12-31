namespace OrderPro.Modules.Engagement.UnitTests.Discounts;

public sealed class DiscountReservationPathTests
{
    [Fact]
    public void Reserve_handler_uses_scoped_quote_evaluation_and_resource_locks()
    {
        string source = ReadSource(
            "src",
            "Modules",
            "Engagement",
            "src",
            "OrderPro.Modules.Engagement.Application",
            "Discounts",
            "Commands",
            "ReserveDiscounts",
            "ReserveDiscountsCommandHandler.cs");

        Assert.Contains("DiscountQuoteEvaluator.EvaluateAsync", source, StringComparison.Ordinal);
        Assert.Contains("GetManyForReservationAsync", source, StringComparison.Ordinal);
        Assert.Contains("TryLockDiscountResourcesAsync", source, StringComparison.Ordinal);
        Assert.DoesNotContain("GetRunningForUpdateAsync", source, StringComparison.Ordinal);
        Assert.DoesNotContain("TryLockDiscountReservationsAsync", source, StringComparison.Ordinal);
        Assert.DoesNotContain("engagement-discount-reserve", source, StringComparison.Ordinal);
        Assert.DoesNotContain("Include(x => x.Customers)", source, StringComparison.Ordinal);
    }

    [Fact]
    public void Reservation_header_load_does_not_include_audience_collections()
    {
        string source = ReadSource(
            "src",
            "Modules",
            "Engagement",
            "src",
            "OrderPro.Modules.Engagement.Infrastructure",
            "Discounts",
            "Commands",
            "DiscountCommandRepository.cs");

        int method = source.IndexOf("GetManyForReservationAsync", StringComparison.Ordinal);
        Assert.True(method >= 0);
        string body = source[method..source.IndexOf("GetRunningForUpdateAsync", method, StringComparison.Ordinal)];
        Assert.Contains("LoadAsync(x => ids.Contains(x.Id)", body, StringComparison.Ordinal);
        Assert.DoesNotContain("Targets", body, StringComparison.Ordinal);
        Assert.DoesNotContain("Include(", body, StringComparison.Ordinal);
    }

    private static string ReadSource(params string[] relative)
    {
        DirectoryInfo? dir = new(AppContext.BaseDirectory);
        while (dir is not null)
        {
            string candidate = Path.Combine([dir.FullName, .. relative]);
            if (File.Exists(candidate))
            {
                return File.ReadAllText(candidate);
            }

            dir = dir.Parent;
        }

        throw new InvalidOperationException($"{relative[^1]} not found from test output directory.");
    }
}
