using System.Net;
using System.Text;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.Ordering.Application.Abstractions.Catalog;
using OrderPro.Modules.Ordering.Application.Abstractions.Engagement;
using OrderPro.Modules.Ordering.Application.Carts;
using OrderPro.Modules.Ordering.Application.Carts.Queries.GetCart;
using OrderPro.Modules.Ordering.Domain;
using OrderPro.Modules.Ordering.Infrastructure.Http;
using OrderPro.Modules.Catalog.PublicApi;
using OrderPro.Modules.Customers.PublicApi;
using OrderPro.Modules.Engagement.PublicApi;

namespace OrderPro.Modules.Ordering.IntegrationTests;

public sealed class PriceCartRecoveryTests
{
    private static readonly Guid UserId = Guid.Parse("10000000-0000-0000-0000-000000000001");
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
    public async Task Unauthorized_price_cart_is_not_a_recoverable_http_failure()
    {
        Result<CartPricingBundle> result = await Send(HttpStatusCode.Unauthorized, "");
        Assert.True(result.IsFailure);
        Assert.Equal(OrderingErrors.DiscountQuoteUnauthorized.Code, result.Error.Code);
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
            UserId,
            "token",
            CancellationToken.None,
            Facts(),
            (_, _, status) => stages.Add(status));

        // PublicApi path maps unsuccessful PriceCart to DiscountQuoteFailed (no HTTP timeout code).
        Assert.Contains("fallback", stages);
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
            UserId,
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
            UserId,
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
            UserId,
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
            UserId,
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

    private sealed class NoCatalogCalls : ICatalogQueryApi, ICatalogImportApi
    {
        public Task<Result<IReadOnlyList<CatalogProductDiscountFacts>>> GetProductDiscountFactsManyAsync(
            IReadOnlyList<Guid> productIds,
            Guid customerId,
            Guid storeId,
            Guid userId,
            CancellationToken cancellationToken = default) =>
            throw new InvalidOperationException("known facts must not be read again");

        public Task<Result<CatalogProductDiscountFacts>> GetProductDiscountFactsAsync(
            Guid productId,
            Guid customerId,
            Guid storeId,
            Guid userId,
            CancellationToken cancellationToken = default) =>
            throw new InvalidOperationException("known facts must not be read again");





        public Task<IReadOnlyList<OrderPro.Modules.Catalog.PublicApi.CatalogProductLookupItem>> LookupProductsAsync(
            IReadOnlyCollection<Guid> productIds,
            CancellationToken cancellationToken = default) =>
            throw new NotSupportedException();
    
        public Task<ImportCatalogBrandsResponse> ImportBrandsAsync(
            ImportCatalogBrandsRequest request,
            CancellationToken cancellationToken = default) =>
            throw new NotSupportedException();
        public Task<ImportCatalogCategoriesResponse> ImportCategoriesAsync(
            ImportCatalogCategoriesRequest request,
            CancellationToken cancellationToken = default) =>
            throw new NotSupportedException();
        public Task<ImportCatalogProductCategoriesResponse> ImportProductCategoriesAsync(
            ImportCatalogProductCategoriesRequest request,
            CancellationToken cancellationToken = default) =>
            throw new NotSupportedException();
        public Task<ImportCatalogProductsResponse> ImportProductsAsync(
            ImportCatalogProductsRequest request,
            CancellationToken cancellationToken = default) =>
            throw new NotSupportedException();
    }

    private sealed class Audience : ICustomerStoreAccessApi
    {
        Task<bool> ICustomerStoreAccessApi.CanAccessStoreOrderHistoryAsync(
            Guid userId, Guid customerId, Guid storeId, CancellationToken cancellationToken) =>
            Task.FromResult(false);

        Task<Result<IReadOnlyList<Guid>>> ICustomerStoreAccessApi.GetOrderableVendorBranchIdsAsync(
            Guid userId,
            Guid customerId,
            Guid storeId,
            bool delegated,
            CancellationToken cancellationToken) =>
            Task.FromResult(Result.Failure<IReadOnlyList<Guid>>(
                Error.Problem("Customers.OrderableBranchesUnavailable", "Orderable branches are not available.")));

        Task<Result<IReadOnlyList<CustomerOrderableBranch>>> ICustomerStoreAccessApi.GetOrderableBranchesAsync(
            Guid userId,
            Guid customerId,
            Guid storeId,
            bool delegated,
            CancellationToken cancellationToken) =>
            Task.FromResult(Result.Failure<IReadOnlyList<CustomerOrderableBranch>>(
                Error.Problem("Customers.OrderableBranchesUnavailable", "Orderable branches are not available.")));

        Task<Result> ICustomerStoreAccessApi.EnsurePricingScopeAsync(
            Guid? customerId,
            Guid? storeId,
            Guid userId,
            CancellationToken cancellationToken) =>
            Task.FromResult(Result.Failure(
                Error.Problem("Customers.PricingScopeUnavailable", "Pricing scope is not available.")));

        Task<VendorBranchAccessRequestStatus?> ICustomerStoreAccessApi.GetLatestVendorBranchAccessRequestStatusAsync(
            Guid storeId,
            Guid customerId,
            Guid vendorId,
            CancellationToken cancellationToken) =>
            throw new NotSupportedException();

        Task<bool> ICustomerStoreAccessApi.CanAccessFinancialScopeAsync(
            Guid userId,
            Guid customerId,
            CancellationToken cancellationToken) =>
            Task.FromResult(false);

        Task<Result<bool>> ICustomerStoreAccessApi.CheckStoreAccessAsync(
            Guid userId, Guid customerId, Guid storeId, CancellationToken cancellationToken) =>
            throw new NotSupportedException();

        Task<Result<bool>> ICustomerStoreAccessApi.ValidateActiveResourceScopeAsync(
            Guid customerId, Guid? storeId, CancellationToken cancellationToken) =>
            throw new NotSupportedException();

        Task<Result<CustomerStorefrontAudience>> ICustomerStoreAccessApi.GetStorefrontAudienceForUserAsync(
            Guid userId, Guid customerId, Guid storeId, CancellationToken cancellationToken) =>
            throw new NotSupportedException();

        Task<Result<CustomerDiscountCategories>> ICustomerStoreAccessApi.GetDiscountCategoriesAsync(
            Guid userId, Guid customerId, Guid? storeId, CancellationToken cancellationToken) =>
            throw new NotSupportedException();

        Task<Result<VendorBranchAccessRequestStatus?>> ICustomerStoreAccessApi.LookupVendorBranchAccessRequestStatusAsync(
            Guid storeId, Guid customerId, Guid vendorId, CancellationToken cancellationToken) =>
            throw new NotSupportedException();

        public Task<CustomerDiscountAudienceLookup> GetDiscountAudienceAsync(
            Guid userId,
            Guid customerId,
            Guid? storeId,
            bool delegated = false,
            CancellationToken cancellationToken = default) =>
            Task.FromResult(new CustomerDiscountAudienceLookup(
                true,
                new CustomerDiscountAudience(
                    customerId, storeId, [], [], null, null, "", "", "", "", "", "", "", "", "", "")));

        public Task<bool> IsStoreAccessibleAsync(
            Guid userId,
            Guid customerId,
            Guid storeId,
            CancellationToken cancellationToken = default) =>
            throw new NotSupportedException();

        public Task<CustomerStorefrontAudienceLookup> GetStorefrontAudienceAsync(
            Guid userId,
            Guid customerId,
            Guid storeId,
            CancellationToken cancellationToken = default) =>
            throw new NotSupportedException();
    }

    private class OnceFallbackDiscounts : IEngagementPricingApi, IEngagementReservationApi
    {
        public int PreviewCalls { get; private set; }
        public int QuoteCalls { get; private set; }

        public virtual Task<EngagementCartPricingResult> PriceCartAsync(
            Guid? customerId,
            IReadOnlyList<Guid> customerCategoryIds,
            IReadOnlyList<Guid> storeCategoryIds,
            IReadOnlyList<string> couponCodes,
            IReadOnlyList<EngagementCartPriceLine> previewLines,
            IReadOnlyList<EngagementCartPriceLine> quoteLines,
            Guid? paymentMethodId = null,
            CancellationToken cancellationToken = default) =>
            Task.FromResult(new EngagementCartPricingResult(false, [], null));

        public virtual Task<EngagementCartPricingResult> PreviewCartPricesAsync(
            Guid? customerId,
            IReadOnlyList<Guid> customerCategoryIds,
            IReadOnlyList<Guid> storeCategoryIds,
            IReadOnlyList<EngagementCartPriceLine> lines,
            CancellationToken cancellationToken = default)
        {
            PreviewCalls++;
            return Task.FromResult(new EngagementCartPricingResult(
                true,
                [
                    .. lines.Select(line => new EngagementCartPricePreview(
                        line.ProductId,
                        8m,
                        2,
                        line.ItemId,
                        0,
                        line.UnitPriceMinorUnits,
                        8m,
                        line.Quantity,
                        line.CorrelationId))
                ],
                null));
        }

        public virtual Task<EngagementCartPricingResult> QuoteCartAsync(
            Guid customerId,
            IReadOnlyList<Guid> customerCategoryIds,
            IReadOnlyList<Guid> storeCategoryIds,
            IReadOnlyList<string> couponCodes,
            IReadOnlyList<EngagementCartPriceLine> lines,
            Guid? paymentMethodId = null,
            CancellationToken cancellationToken = default)
        {
            QuoteCalls++;
            long subtotal = lines.Sum(line => line.UnitPriceMinorUnits * line.Quantity);
            EngagementCartDiscountAllocation[] allocations =
            [
                .. lines.Select(line => new EngagementCartDiscountAllocation(
                    line.ItemId,
                    (long)decimal.Round(line.UnitPriceMinorUnits * line.Quantity * 0.04m, 0, MidpointRounding.AwayFromZero)))
            ];
            long discount = allocations.Sum(allocation => allocation.AmountMinorUnits);
            return Task.FromResult(new EngagementCartPricingResult(
                true,
                [],
                new EngagementCartQuote(
                    subtotal,
                    discount,
                    subtotal - discount,
                    [
                        new EngagementAppliedCartDiscount(
                            ProductId,
                            "Volume",
                            "",
                            discount,
                            12,
                            allocations)
                    ])));
        }

        public Task<IReadOnlyList<EngagementStaleReservation>> ListStaleReservationsAsync(
            DateTime olderThanUtc,
            int limit,
            DateTime? afterExpiresAtUtc = null,
            Guid? afterReservationId = null,
            CancellationToken cancellationToken = default) =>
            throw new NotSupportedException();

        public Task<EngagementReservationCommitResult> ReleaseReservationAsync(
            Guid reservationId,
            Guid orderId,
            CancellationToken cancellationToken = default) =>
            throw new NotSupportedException();

        public Task<EngagementReservationCommitResult> CommitReservationAsync(
            Guid reservationId,
            Guid orderId,
            CancellationToken cancellationToken = default) =>
            throw new NotSupportedException();

        public Task<bool> IsReservationCommittedAsync(
            Guid reservationId,
            Guid orderId,
            CancellationToken cancellationToken = default) =>
            throw new NotSupportedException();

        public Task<EngagementReservationRecoveryStatus> GetReservationRecoveryStatusAsync(
            Guid reservationId,
            Guid orderId,
            CancellationToken cancellationToken = default) =>
            throw new NotSupportedException();

        public Task<IReadOnlyList<EngagementPricePreviewResult>> PreviewProductPricesAsync(
            IReadOnlyList<EngagementPricePreviewItem> items,
            Guid? customerId,
            IReadOnlyList<Guid> customerCategoryIds,
            IReadOnlyList<Guid> storeCategoryIds,
            Guid? vendorId = null,
            CancellationToken cancellationToken = default) =>
            throw new NotSupportedException();

        public Task<EngagementDiscountReservationResult> ReserveDiscountsAsync(
            Guid orderId,
            Guid customerId,
            IReadOnlyList<Guid> customerCategoryIds,
            IReadOnlyList<Guid> storeCategoryIds,
            Guid paymentMethodId,
            IReadOnlyList<string> couponCodes,
            IReadOnlyList<EngagementCartPriceLine> lines,
            CancellationToken cancellationToken = default) =>
            throw new NotSupportedException();
    }

    private sealed class MatchedBundleDiscounts : OnceFallbackDiscounts
    {
        public override Task<EngagementCartPricingResult> PriceCartAsync(
            Guid? customerId,
            IReadOnlyList<Guid> customerCategoryIds,
            IReadOnlyList<Guid> storeCategoryIds,
            IReadOnlyList<string> couponCodes,
            IReadOnlyList<EngagementCartPriceLine> previewLines,
            IReadOnlyList<EngagementCartPriceLine> quoteLines,
            Guid? paymentMethodId = null,
            CancellationToken cancellationToken = default)
        {
            long subtotal = quoteLines.Sum(line => line.UnitPriceMinorUnits * line.Quantity);
            return Task.FromResult(new EngagementCartPricingResult(
                true,
                [
                    new EngagementCartPricePreview(ProductId, 8m, 1, SecondItemId, 0, 500, 8m),
                    new EngagementCartPricePreview(ProductId, 100m, 1, FirstItemId, 12000, 0, 100m)
                ],
                new EngagementCartQuote(
                    subtotal,
                    12000,
                    subtotal - 12000,
                    [
                        new EngagementAppliedCartDiscount(
                            ProductId,
                            "Full",
                            "",
                            12000,
                            12,
                            [
                                new EngagementCartDiscountAllocation(FirstItemId, 12000),
                                new EngagementCartDiscountAllocation(SecondItemId, 0)
                            ])
                    ])));
        }
    }

    private sealed class BothFailDiscounts : OnceFallbackDiscounts
    {
        public override Task<EngagementCartPricingResult> PreviewCartPricesAsync(
            Guid? customerId,
            IReadOnlyList<Guid> customerCategoryIds,
            IReadOnlyList<Guid> storeCategoryIds,
            IReadOnlyList<EngagementCartPriceLine> lines,
            CancellationToken cancellationToken = default) =>
            Task.FromResult(new EngagementCartPricingResult(false, [], null));

        public override Task<EngagementCartPricingResult> QuoteCartAsync(
            Guid customerId,
            IReadOnlyList<Guid> customerCategoryIds,
            IReadOnlyList<Guid> storeCategoryIds,
            IReadOnlyList<string> couponCodes,
            IReadOnlyList<EngagementCartPriceLine> lines,
            Guid? paymentMethodId = null,
            CancellationToken cancellationToken = default) =>
            Task.FromResult(new EngagementCartPricingResult(false, [], null));
    }

    private sealed class DuplicatePreviewDiscounts : OnceFallbackDiscounts
    {
        public override Task<EngagementCartPricingResult> PriceCartAsync(
            Guid? customerId,
            IReadOnlyList<Guid> customerCategoryIds,
            IReadOnlyList<Guid> storeCategoryIds,
            IReadOnlyList<string> couponCodes,
            IReadOnlyList<EngagementCartPriceLine> previewLines,
            IReadOnlyList<EngagementCartPriceLine> quoteLines,
            Guid? paymentMethodId = null,
            CancellationToken cancellationToken = default)
        {
            var row = new EngagementCartPricePreview(ProductId, 4m, 1, FirstItemId, 0, 1000, 4m);
            return Task.FromResult(new EngagementCartPricingResult(
                true,
                [row, row],
                new EngagementCartQuote(1000, 0, 1000, [])));
        }
    }

    private sealed class TimedOutBundleDiscounts : OnceFallbackDiscounts
    {
        public override Task<EngagementCartPricingResult> PriceCartAsync(
            Guid? customerId,
            IReadOnlyList<Guid> customerCategoryIds,
            IReadOnlyList<Guid> storeCategoryIds,
            IReadOnlyList<string> couponCodes,
            IReadOnlyList<EngagementCartPriceLine> previewLines,
            IReadOnlyList<EngagementCartPriceLine> quoteLines,
            Guid? paymentMethodId = null,
            CancellationToken cancellationToken = default) =>
            Task.FromResult(new EngagementCartPricingResult(false, [], null));
    }
}
