using System.Net;
using System.Text;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.Ordering.Application.Abstractions.Catalog;
using OrderPro.Modules.Ordering.Application.Abstractions.Customers;
using OrderPro.Modules.Ordering.Application.Abstractions.Engagement;
using OrderPro.Modules.Ordering.Application.Carts;
using OrderPro.Modules.Ordering.Application.Carts.Queries.GetCart;
using OrderPro.Modules.Ordering.Domain;
using OrderPro.Modules.Ordering.Infrastructure.Http;

namespace OrderPro.Modules.Ordering.IntegrationTests;

public sealed class PriceCartRecoveryTests
{
    private static readonly Guid CustomerId = Guid.Parse("10000000-0000-0000-0000-000000000002");
    private static readonly Guid StoreId = Guid.Parse("10000000-0000-0000-0000-000000000003");
    private static readonly Guid FirstItemId = Guid.Parse("30000000-0000-0000-0000-000000000001");
    private static readonly Guid SecondItemId = Guid.Parse("30000000-0000-0000-0000-000000000002");
    private static readonly Guid ProductId = Guid.Parse("20000000-0000-0000-0000-000000000001");

    [Fact]
    public async Task Empty_not_found_does_not_throw()
    {
        Result<CartPricingBundle> result = await Send(HttpStatusCode.NotFound, "");
        Assert.True(result.IsFailure);
    }

    [Fact]
    public async Task Html_bad_gateway_is_recoverable()
    {
        Result<CartPricingBundle> result = await Send(HttpStatusCode.BadGateway, "<html>down</html>");
        Assert.True(result.IsFailure);
    }

    [Fact]
    public async Task Successful_status_with_broken_json_is_recoverable()
    {
        Result<CartPricingBundle> result = await Send(HttpStatusCode.OK, "{");
        Assert.True(result.IsFailure);
    }

    [Fact]
    public async Task Dependency_timeout_is_recoverable()
    {
        Result<CartPricingBundle> result = await Send(HttpStatusCode.OK, "{}", timeout: true);
        Assert.True(result.IsFailure);
        Assert.Equal(OrderingErrors.DiscountQuoteTimedOut.Code, result.Error.Code);
    }

    [Fact]
    public async Task Timed_out_price_cart_logs_fallback_timeout_stage()
    {
        var discounts = new TimedOutBundleDiscounts();
        var stages = new List<string>();
        CartResponse priced = await CartDisplayPriceApplier.ApplyCartAsync(
            SampleCart(),
            new NoCatalogCalls(),
            new Audience(),
            discounts,
            "token",
            CancellationToken.None,
            Facts(),
            (_, _, status) => stages.Add(status));

        Assert.Contains("fallback-timeout", stages);
        Assert.Equal(12, priced.VendorBranches[0].Items[0].Quantity);
    }

    [Fact]
    public async Task Caller_cancellation_propagates()
    {
        using var cancellation = new CancellationTokenSource();
        await cancellation.CancelAsync();
        EngagementDiscountClient client = Client(_ => new HttpResponseMessage(HttpStatusCode.OK));
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => client.PriceCartAsync(
            CustomerId, [], [], [], [Line(FirstItemId)], [QuoteLine(FirstItemId)], "token", cancellation.Token));
    }

    [Fact]
    public async Task Complete_success_returns_preview_and_quote()
    {
        string body =
            "{\"previews\":[{\"productId\":\"" + ProductId + "\",\"discountPercent\":8,\"suggestedQuantity\":2,\"itemId\":\"" + FirstItemId + "\",\"lineDiscountAmountMinorUnits\":100,\"finalPriceMinorUnits\":0,\"maxMarginPercent\":8}]," +
            "\"quote\":{\"subtotalMinorUnits\":1000,\"discountMinorUnits\":1000,\"totalMinorUnits\":0,\"applied\":[{\"discountId\":\"" + ProductId + "\",\"name\":\"Full\",\"code\":\"\",\"amountMinorUnits\":1000,\"reservedQuantity\":1,\"allocations\":[{\"itemId\":\"" + FirstItemId + "\",\"amountMinorUnits\":1000}]}]}}";
        Result<CartPricingBundle> result = await Send(HttpStatusCode.OK, body);
        Assert.True(result.IsSuccess);
        Assert.Equal(1000, result.Value.Quote!.DiscountMinorUnits);
        Assert.Equal(8m, result.Value.Previews[0].MaxMarginPercent);
    }

    [Fact]
    public async Task Failed_combined_call_uses_preview_and_quote_once_and_keeps_quantity()
    {
        var discounts = new OnceFallbackDiscounts();
        CartResponse cart = SampleCart();
        var stages = new List<string>();
        CartResponse priced = await CartDisplayPriceApplier.ApplyCartAsync(
            cart,
            new NoCatalogCalls(),
            new Audience(),
            discounts,
            "token",
            CancellationToken.None,
            Facts(),
            (_, _, status) => stages.Add(status));

        Assert.Equal(1, discounts.PreviewCalls);
        Assert.Equal(1, discounts.QuoteCalls);
        Assert.Equal(12, priced.VendorBranches[0].Items[0].Quantity);
        Assert.Equal(4m, priced.VendorBranches[0].Items[0].Price.CurrentMarginPercent);
        Assert.Equal(8m, priced.VendorBranches[0].Items[0].Price.MaxMarginPercent);
        Assert.Contains("fallback", stages);
        Assert.Contains("separate", stages);
    }

    [Fact]
    public async Task Swapped_preview_rows_follow_item_id_and_full_discount_stays_zero()
    {
        var discounts = new MatchedBundleDiscounts();
        CartResponse priced = await CartDisplayPriceApplier.ApplyCartAsync(
            TwoLineCart(),
            new NoCatalogCalls(),
            new Audience(),
            discounts,
            "token",
            CancellationToken.None,
            Facts());

        CartItemResponse first = priced.VendorBranches[0].Items.Single(item => item.Id == FirstItemId);
        CartItemResponse second = priced.VendorBranches[0].Items.Single(item => item.Id == SecondItemId);
        Assert.Equal(0m, first.Price.FinalPrice);
        Assert.Equal(100m, first.Price.CurrentMarginPercent);
        Assert.NotEqual(8m, first.Price.CurrentMarginPercent);
        Assert.Equal(8m, second.Price.MaxMarginPercent);
        Assert.True(priced.PricingComplete);
        Assert.Equal(12, first.Quantity);
        Assert.Equal(3, second.Quantity);
    }

    [Fact]
    public async Task Duplicate_or_unknown_preview_keeps_pricing_incomplete()
    {
        var discounts = new DuplicatePreviewDiscounts();
        CartResponse priced = await CartDisplayPriceApplier.ApplyCartAsync(
            SampleCart(),
            new NoCatalogCalls(),
            new Audience(),
            discounts,
            "token",
            CancellationToken.None,
            Facts());
        Assert.False(priced.PricingComplete);
    }

    [Fact]
    public async Task Both_pricing_paths_fail_without_changing_quantity()
    {
        CartResponse priced = await CartDisplayPriceApplier.ApplyCartAsync(
            SampleCart(),
            new NoCatalogCalls(),
            new Audience(),
            new BothFailDiscounts(),
            "token",
            CancellationToken.None,
            Facts());
        Assert.False(priced.PricingComplete);
        Assert.Equal(12, priced.VendorBranches[0].Items[0].Quantity);
    }

    private static async Task<Result<CartPricingBundle>> Send(
        HttpStatusCode status,
        string body,
        bool timeout = false)
    {
        EngagementDiscountClient client = Client(_ =>
        {
            if (timeout)
            {
                throw new TaskCanceledException("dependency timed out");
            }

            return new HttpResponseMessage(status)
            {
                Content = new StringContent(body, Encoding.UTF8, "application/json")
            };
        });
        return await client.PriceCartAsync(
            CustomerId, [], [], [], [Line(FirstItemId)], [QuoteLine(FirstItemId)], "token", CancellationToken.None);
    }

#pragma warning disable CA2000
    private static EngagementDiscountClient Client(Func<HttpRequestMessage, HttpResponseMessage> respond)
    {
        var handler = new ScriptHandler(respond);
        var http = new HttpClient(handler, disposeHandler: true) { BaseAddress = new Uri("http://ordering.test/") };
        return new EngagementDiscountClient(http);
    }
#pragma warning restore CA2000

    private static CartPricePreviewLine Line(Guid itemId) =>
        new(ProductId, 1000, 12, 1, [], null, itemId);

    private static DiscountQuoteLine QuoteLine(Guid itemId) =>
        new(itemId, ProductId, null, 12, 1000, 1, []);

    private static Dictionary<Guid, CatalogDiscountFacts> Facts() =>
        new()
        {
            [ProductId] = new CatalogDiscountFacts(ProductId, "Goods", "SKU", "piece", 1, 1000, 1, 1, 0m, [], null, null)
        };

    private static CartResponse SampleCart() => CartWith(
        Item(FirstItemId, 12, 1000));

    private static CartResponse TwoLineCart() => CartWith(
        Item(FirstItemId, 12, 1000),
        Item(SecondItemId, 3, 500));

    private static CartItemResponse Item(Guid itemId, int quantity, long unit) =>
        new(
            itemId,
            new CartProductRef(ProductId, "Goods"),
            Guid.Parse("40000000-0000-0000-0000-000000000001"),
            new CartPriceRef(Guid.Empty, unit),
            quantity,
            1,
            1000,
            1,
            1,
            unit,
            unit * quantity,
            "IRR",
            DateTime.UnixEpoch,
            DateTime.UnixEpoch,
            null,
            "1");

    private static CartResponse CartWith(params CartItemResponse[] items) =>
        new(
            Guid.Parse("50000000-0000-0000-0000-000000000001"),
            CustomerId,
            StoreId,
            [],
            items.Sum(item => item.UnitPriceMinorUnits * item.Quantity),
            0,
            items.Sum(item => item.UnitPriceMinorUnits * item.Quantity),
            "IRR",
            "1",
            false,
            [
                new CartVendorBranchResponse(
                    Guid.Parse("60000000-0000-0000-0000-000000000001"),
                    "Vendor",
                    Guid.Parse("60000000-0000-0000-0000-000000000002"),
                    "Branch",
                    items,
                    0,
                    0,
                    0,
                    0)
            ]);

    private sealed class ScriptHandler(Func<HttpRequestMessage, HttpResponseMessage> respond) : HttpMessageHandler
    {
        protected override Task<HttpResponseMessage> SendAsync(
            HttpRequestMessage request,
            CancellationToken cancellationToken)
        {
            cancellationToken.ThrowIfCancellationRequested();
            return Task.FromResult(respond(request));
        }
    }

    private sealed class NoCatalogCalls : ICatalogRuleClient
    {
        public Task<Result<IReadOnlyDictionary<Guid, CatalogDiscountFacts>>> GetManyAsync(
            IReadOnlyList<Guid> productIds, Guid customerId, Guid? storeId, string bearer, CancellationToken cancellationToken) =>
            throw new InvalidOperationException("known facts must not be read again");

        public Task<Result<CatalogDiscountFacts>> GetAsync(
            Guid productId, Guid customerId, Guid? storeId, string bearer, CancellationToken cancellationToken) =>
            throw new InvalidOperationException("known facts must not be read again");
    }

    private sealed class Audience : ICustomerRuleClient
    {
        public Task<Result<CustomerDiscountFacts>> GetAsync(
            Guid customerId, Guid? storeId, string bearer, CancellationToken cancellationToken) =>
            Task.FromResult(Result.Success(new CustomerDiscountFacts(
                customerId, storeId, [], [], null, null, "", "", "", "", "", "", "", "", "", "")));
    }

    private class OnceFallbackDiscounts : IEngagementDiscountClient
    {
        public int PreviewCalls { get; private set; }
        public int QuoteCalls { get; private set; }

        public virtual Task<Result<CartPricingBundle>> PriceCartAsync(
            Guid? customerId, IReadOnlyList<Guid> customerCategories, IReadOnlyList<Guid> storeCategories,
            IReadOnlyList<string> coupons, IReadOnlyList<CartPricePreviewLine> previewLines,
            IReadOnlyList<DiscountQuoteLine> quoteLines, string bearer, CancellationToken cancellationToken,
            Guid? paymentMethodId = null) =>
            Task.FromResult(Result.Failure<CartPricingBundle>(OrderingErrors.DiscountQuoteFailed));

        public virtual Task<Result<IReadOnlyList<CartPricePreviewResult>>> PreviewPricesAsync(
            Guid? customerId, IReadOnlyList<Guid> customerCategories, IReadOnlyList<Guid> storeCategories,
            IReadOnlyList<CartPricePreviewLine> lines, string bearer, CancellationToken cancellationToken,
            IReadOnlyList<string>? couponCodes = null)
        {
            PreviewCalls++;
            return Task.FromResult(Result.Success<IReadOnlyList<CartPricePreviewResult>>(
                [.. lines.Select(line => new CartPricePreviewResult(line.ProductId, 8m, 2, line.ItemId, 0, line.UnitPriceMinorUnits, 8m))]));
        }

        public virtual Task<Result<CheckoutDiscountQuote>> QuoteAsync(
            Guid customerId, IReadOnlyList<Guid> customerCategories, IReadOnlyList<Guid> storeCategories,
            IReadOnlyList<string> coupons, IReadOnlyList<DiscountQuoteLine> lines, string bearer,
            CancellationToken cancellationToken, Guid? paymentMethodId = null)
        {
            QuoteCalls++;
            long subtotal = lines.Sum(line => line.UnitPriceMinorUnits * line.Quantity);
            DiscountAllocation[] allocations =
            [
                .. lines.Select(line => new DiscountAllocation(
                    line.ItemId,
                    (long)decimal.Round(line.UnitPriceMinorUnits * line.Quantity * 0.04m, 0, MidpointRounding.AwayFromZero)))
            ];
            long discount = allocations.Sum(allocation => allocation.AmountMinorUnits);
            return Task.FromResult(Result.Success(new CheckoutDiscountQuote(
                subtotal, discount, subtotal - discount,
                [new AppliedCheckoutDiscount(ProductId, "Volume", "", discount, 12, allocations)])));
        }

        public Task<Result<DiscountProductCandidates>> GetProductCandidatesAsync(
            Guid customerId, IReadOnlyList<Guid> customerCategories, IReadOnlyList<Guid> storeCategories,
            string bearer, CancellationToken cancellationToken, IReadOnlyList<string>? couponCodes = null, Guid? storeId = null) => throw new NotSupportedException();

        public Task<Result<IReadOnlyList<DiscountQuoteAlternativeResult>>> QuoteAlternativesAsync(
            Guid customerId, IReadOnlyList<Guid> customerCategories, IReadOnlyList<Guid> storeCategories,
            IReadOnlyList<string> coupons, IReadOnlyList<DiscountQuoteAlternative> alternatives, string bearer,
            CancellationToken cancellationToken, Guid? paymentMethodId = null) =>
            throw new NotSupportedException();

        public Task<Result<CheckoutDiscountReservation>> ReserveAsync(
            Guid orderId, Guid customerId, IReadOnlyList<Guid> customerCategories, IReadOnlyList<Guid> storeCategories,
            Guid paymentMethodId, IReadOnlyList<string> coupons, IReadOnlyList<DiscountQuoteLine> lines, string bearer,
            CancellationToken cancellationToken) => throw new NotSupportedException();

        public Task<Result> ReleaseAsync(Guid reservationId, Guid orderId, string bearer, CancellationToken cancellationToken) =>
            throw new NotSupportedException();

        public Task<Result> CommitAsync(Guid reservationId, Guid orderId, string bearer, CancellationToken cancellationToken) =>
            throw new NotSupportedException();
    }

    private sealed class MatchedBundleDiscounts : OnceFallbackDiscounts
    {
        public override Task<Result<CartPricingBundle>> PriceCartAsync(
            Guid? customerId, IReadOnlyList<Guid> customerCategories, IReadOnlyList<Guid> storeCategories,
            IReadOnlyList<string> coupons, IReadOnlyList<CartPricePreviewLine> previewLines,
            IReadOnlyList<DiscountQuoteLine> quoteLines, string bearer, CancellationToken cancellationToken,
            Guid? paymentMethodId = null)
        {
            CartPricePreviewResult[] previews =
            [
                new(ProductId, 8m, 1, SecondItemId, 0, 500, 8m),
                new(ProductId, 100m, 1, FirstItemId, 12000, 0, 100m)
            ];
            long subtotal = quoteLines.Sum(line => line.UnitPriceMinorUnits * line.Quantity);
            DiscountAllocation[] allocations =
            [
                new(FirstItemId, 12000),
                new(SecondItemId, 0)
            ];
            return Task.FromResult(Result.Success(new CartPricingBundle(
                previews,
                new CheckoutDiscountQuote(subtotal, 12000, subtotal - 12000,
                    [new AppliedCheckoutDiscount(ProductId, "Full", "", 12000, 12, allocations)]))));
        }
    }

    private sealed class BothFailDiscounts : OnceFallbackDiscounts
    {
        public override Task<Result<IReadOnlyList<CartPricePreviewResult>>> PreviewPricesAsync(
            Guid? customerId, IReadOnlyList<Guid> customerCategories, IReadOnlyList<Guid> storeCategories,
            IReadOnlyList<CartPricePreviewLine> lines, string bearer, CancellationToken cancellationToken,
            IReadOnlyList<string>? couponCodes = null) =>
            Task.FromResult(Result.Failure<IReadOnlyList<CartPricePreviewResult>>(OrderingErrors.DiscountQuoteFailed));

        public override Task<Result<CheckoutDiscountQuote>> QuoteAsync(
            Guid customerId, IReadOnlyList<Guid> customerCategories, IReadOnlyList<Guid> storeCategories,
            IReadOnlyList<string> coupons, IReadOnlyList<DiscountQuoteLine> lines, string bearer,
            CancellationToken cancellationToken, Guid? paymentMethodId = null) =>
            Task.FromResult(Result.Failure<CheckoutDiscountQuote>(OrderingErrors.DiscountQuoteFailed));
    }

    private sealed class DuplicatePreviewDiscounts : OnceFallbackDiscounts
    {
        public override Task<Result<CartPricingBundle>> PriceCartAsync(
            Guid? customerId, IReadOnlyList<Guid> customerCategories, IReadOnlyList<Guid> storeCategories,
            IReadOnlyList<string> coupons, IReadOnlyList<CartPricePreviewLine> previewLines,
            IReadOnlyList<DiscountQuoteLine> quoteLines, string bearer, CancellationToken cancellationToken,
            Guid? paymentMethodId = null)
        {
            CartPricePreviewResult row = new(ProductId, 4m, 1, FirstItemId, 0, 1000, 4m);
            return Task.FromResult(Result.Success(new CartPricingBundle(
                [row, row],
                new CheckoutDiscountQuote(1000, 0, 1000, []))));
        }
    }

    private sealed class TimedOutBundleDiscounts : OnceFallbackDiscounts
    {
        public override Task<Result<CartPricingBundle>> PriceCartAsync(
            Guid? customerId, IReadOnlyList<Guid> customerCategories, IReadOnlyList<Guid> storeCategories,
            IReadOnlyList<string> coupons, IReadOnlyList<CartPricePreviewLine> previewLines,
            IReadOnlyList<DiscountQuoteLine> quoteLines, string bearer, CancellationToken cancellationToken,
            Guid? paymentMethodId = null) =>
            Task.FromResult(Result.Failure<CartPricingBundle>(OrderingErrors.DiscountQuoteTimedOut));
    }
}
