using System.Reflection;
using System.Text.Json;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.Assistant.Application.Abstractions.Catalog;
using OrderPro.Modules.Assistant.Application.Abstractions.Data;
using OrderPro.Modules.Assistant.Application.Abstractions.Http;
using OrderPro.Modules.Assistant.Application.Abstractions.Safety;
using OrderPro.Modules.Assistant.Application.Abstractions.Tools;
using OrderPro.Modules.Assistant.Application.Assistant;
using OrderPro.Modules.Assistant.Application.Commerce;
using OrderPro.Modules.Assistant.Application.Ordering;
using OrderPro.Modules.Assistant.Application.Pricing;
using OrderPro.Modules.Assistant.Application.Tools;
using OrderPro.Modules.Assistant.Domain;
using OrderPro.Modules.Assistant.Domain.CheckoutPreviews;
using OrderPro.Modules.Assistant.Domain.Conversations;
using OrderPro.Modules.Assistant.UnitTests.Fakes;
using OrderPro.Modules.Catalog.PublicApi;
using OrderPro.Modules.Customers.PublicApi;
using OrderPro.Modules.Engagement.PublicApi;
using OrderPro.Modules.Finance.PublicApi;
using OrderPro.Modules.Ordering.PublicApi;
using OrderPro.Modules.Pricing.PublicApi;
using MediatR;

namespace OrderPro.Modules.Assistant.UnitTests.Assistant;

public sealed class AssistantCommerceParityRegressionTests
{
    private static readonly Guid ProductId = Guid.Parse("aaaaaaaa-aaaa-aaaa-aaaa-aaaaaaaaaaaa");
    private static readonly Guid CustomerId = Guid.Parse("11111111-1111-1111-1111-111111111111");
    private static readonly Guid StoreId = Guid.Parse("22222222-2222-2222-2222-222222222222");
    private static readonly Guid VendorId = Guid.Parse("33333333-3333-3333-3333-333333333333");
    private static readonly Guid CartId = Guid.Parse("bbbbbbbb-bbbb-bbbb-bbbb-bbbbbbbbbbbb");
    private static readonly Guid OrderId = Guid.Parse("eeeeeeee-eeee-eeee-eeee-eeeeeeeeeeee");
    private static readonly Guid BranchId = Guid.Parse("44444444-4444-4444-4444-444444444444");

    [Theory]
    [InlineData("add_to_cart", "رب اضافه نکن")]
    [InlineData("fill_shelf_from_filters", "فقط فیلترها را نشان بده")]
    [InlineData("complete_scheduled_visit", "ویزیت من چه روزی است؟")]
    [InlineData("reject_personalized_offer", "پیشنهاد چقدر تخفیف دارد؟")]
    [InlineData("schedule_visit_followup", "فقط نحوه پیگیری را بگو")]
    [InlineData("propose_customer_memory", "اطلاعات من را ذخیره نکن")]
    [InlineData("add_to_cart", "اگر این کالا را اضافه کنم چقدر می‌شود؟")]
    [InlineData("preview_checkout", "سفارشم را ثبت نکن")]
    public void Negative_or_question_messages_do_not_grant_write_consent(string tool, string message)
    {
        Assert.False(AssistantToolConsent.Allows(tool, message, [], false));
    }

    [Fact]
    public void Direct_add_request_still_grants_cart_write_consent()
    {
        Assert.True(AssistantToolConsent.Allows("add_to_cart", "همین را اضافه کن", [], false));
    }

    [Fact]
    public void Missing_permissions_do_not_allow_any_tool()
    {
        Assert.False(AssistantToolAccess.Allows("search_products", null));
        Assert.False(AssistantToolAccess.Allows("preview_checkout", null));
        Assert.Empty(AssistantToolAccess.FilterSchemas(
            [new Dictionary<string, object> { ["function"] = new Dictionary<string, object> { ["name"] = "search_products" } }],
            null));
    }

    [Fact]
    public void Unknown_tool_is_denied_even_with_assistant_write()
    {
        var permissions = new HashSet<string>(StringComparer.Ordinal) { AssistantToolAccess.CustomerAssistantWrite };
        Assert.False(AssistantToolAccess.Allows("not_a_real_tool", permissions));
    }

    [Fact]
    public void Empty_object_is_not_generic_success()
    {
        Assert.False(AssistantToolRegistry.ReadSuccess("{}"));
    }

    [Fact]
    public async Task Array_arguments_return_invalid_instead_of_throwing()
    {
        AssistantToolRegistry registry = CreateRegistry(new RecordingGateway(), new FakeOrderingCartApi());
        Result<AssistantToolResult> result = await registry.ExecuteAsync(
            "search_products",
            "[]",
            Allowed("search_products", "رب می‌خواهم"),
            TestContext.Current.CancellationToken);

        Assert.True(result.IsFailure);
        Assert.Equal(AssistantErrors.Invalid.Code, result.Error.Code);
    }

    [Fact]
    public async Task String_terms_days_does_not_throw()
    {
        AssistantToolRegistry registry = CreateRegistry(new RecordingGateway(), new FakeOrderingCartApi());
        Exception? thrown = await Record.ExceptionAsync(() => registry.ExecuteAsync(
            "request_credit_offer",
            """{"terms_days":"10"}""",
            Allowed("request_credit_offer", "درخواست اعتبار 10 روز"),
            TestContext.Current.CancellationToken));

        Assert.Null(thrown);
    }

    [Fact]
    public async Task Empty_order_payload_is_not_reported_as_tool_success()
    {
        AssistantToolRegistry registry = CreateRegistry(new RecordingGateway(), new FakeOrderingCartApi());
        Result<AssistantToolResult> items = await registry.ExecuteAsync(
            "get_order_items",
            $$"""{"order_number":"{{OrderId}}"}""",
            Allowed("get_order_items", "اقلام سفارش را بگو"),
            TestContext.Current.CancellationToken);
        Result<AssistantToolResult> suggestions = await registry.ExecuteAsync(
            "get_cart_discount_suggestions",
            $$"""{"cart_id":"{{CartId}}"}""",
            Allowed("get_cart_discount_suggestions", "پیشنهاد تخفیف سبد"),
            TestContext.Current.CancellationToken);

        Assert.True(items.IsSuccess);
        Assert.False(items.Value.Success);
        Assert.True(suggestions.IsSuccess);
        Assert.False(suggestions.Value.Success);
    }

    [Fact]
    public async Task Confirmed_pricing_sends_catalog_vendor_id_per_line()
    {
        var engagement = new RecordingEngagementApi();
        AssistantProductHit[] priced = [new(ProductId, "رب", null, 1000m, true)];

        await AssistantConfirmedPricing.ApplyAsync(
            engagement,
            new FakeCustomerApi(),
            new FactsCatalog(),
            CustomerId,
            StoreId,
            Guid.NewGuid(),
            priced,
            new Dictionary<Guid, int> { [ProductId] = 1 },
            TestContext.Current.CancellationToken);

        Assert.Equal(VendorId, engagement.LastItems.Single().VendorId);
    }

    [Fact]
    public void Fill_shelf_schema_exposes_quantity_unit_and_real_catalog_filters()
    {
        AssistantToolRegistry registry = CreateRegistry(new RecordingGateway(), new FakeOrderingCartApi());
        string schema = JsonSerializer.Serialize(registry.Schemas);
        int fill = schema.IndexOf("fill_shelf_from_filters", StringComparison.Ordinal);
        Assert.True(fill >= 0);
        string slice = schema[fill..Math.Min(schema.Length, fill + 800)];
        Assert.Contains("quantity", slice, StringComparison.Ordinal);
        Assert.Contains("unit", slice, StringComparison.Ordinal);
        Assert.Contains("brandIds", slice, StringComparison.Ordinal);
        Assert.Contains("vendorIds", slice, StringComparison.Ordinal);
        Assert.Contains("only_available", slice, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Fill_shelf_without_filters_does_not_search_the_invented_term_kala()
    {
        var http = new RecordingGateway();
        AssistantToolRegistry registry = CreateRegistry(http, new FakeOrderingCartApi(CartJson()));
        await registry.ExecuteAsync(
            "fill_shelf_from_filters",
            """{"on_promotion_only":true}""",
            Allowed("fill_shelf_from_filters", "قفسه را پر کن"),
            TestContext.Current.CancellationToken);

        Assert.DoesNotContain(
            http.Paths,
            path => path.Contains("searchTerm=%DA%A9%D8%A7%D9%84%D8%A7", StringComparison.OrdinalIgnoreCase)
                || path.Contains("searchTerm=کالا", StringComparison.Ordinal));
    }

    [Fact]
    public async Task Suggested_repeats_do_not_use_public_promotions()
    {
        var http = new RecordingGateway();
        http.OnGet("v1/engagement/promotions", """{"items":[{"productId":"aaaaaaaa-aaaa-aaaa-aaaa-aaaaaaaaaaaa"}]}""");
        var history = new FakeOrderingPurchaseHistoryApi(
            Result.Success<IReadOnlyList<OrderingTypicalBasketLine>>(
                [new OrderingTypicalBasketLine(ProductId, 12, 3, 3)]));
        AssistantToolRegistry registry = CreateRegistry(http, new FakeOrderingCartApi(CartJson()), history);

        await registry.ExecuteAsync(
            "suggest_promoted_repeats",
            "{}",
            Allowed("suggest_promoted_repeats", "چه کالاهایی تخفیف دارند که قبلا خریدم؟"),
            TestContext.Current.CancellationToken);

        Assert.DoesNotContain(http.Paths, path => path.Contains("engagement/promotions", StringComparison.OrdinalIgnoreCase));
    }

    [Fact]
    public async Task Cart_discount_hints_use_ordering_suggestions_not_public_engagement_hints()
    {
        var http = new RecordingGateway();
        var ordering = new SuggestionOrdering();
        AssistantToolRegistry registry = CreateRegistry(http, ordering);

        Result<AssistantToolResult> result = await registry.ExecuteAsync(
            "get_cart_discount_hints",
            "{}",
            Allowed("get_cart_discount_hints", "تخفیف سبد چیست؟"),
            TestContext.Current.CancellationToken);

        Assert.True(result.IsSuccess);
        Assert.Equal(1, ordering.SuggestionCalls);
        Assert.DoesNotContain(http.Paths, path => path.Contains("promotions/hints", StringComparison.OrdinalIgnoreCase));
    }

    [Fact]
    public async Task Branch_load_failure_makes_commerce_scope_inaccessible()
    {
        CustomerCommerceScope scope = await CustomerCommerceScopeResolver.ResolveAsync(
            new ScopeCustomers(branchFailure: true),
            Guid.NewGuid(),
            CustomerId,
            StoreId,
            new HashSet<string>(StringComparer.Ordinal) { AssistantToolAccess.CustomerAssistantWrite },
            isVisitorSession: false,
            pricingUserId: Guid.Empty,
            visitorVendorBranchId: null,
            TestContext.Current.CancellationToken);

        Assert.False(scope.Accessible);
        Assert.Empty(scope.AllowedVendorIds);
    }

    [Fact]
    public async Task Audience_store_not_allowed_makes_commerce_scope_inaccessible()
    {
        CustomerCommerceScope scope = await CustomerCommerceScopeResolver.ResolveAsync(
            new ScopeCustomers(audience: CustomerStorefrontAudienceStatus.StoreNotAllowed),
            Guid.NewGuid(),
            CustomerId,
            StoreId,
            new HashSet<string>(StringComparer.Ordinal) { AssistantToolAccess.CustomerAssistantWrite },
            isVisitorSession: false,
            pricingUserId: Guid.Empty,
            visitorVendorBranchId: null,
            TestContext.Current.CancellationToken);

        Assert.False(scope.Accessible);
    }

    [Fact]
    public async Task Catalog_search_does_not_query_vendor_outside_allowed_scope()
    {
        var foreignVendor = Guid.Parse("99999999-9999-9999-9999-999999999999");
        var paths = new List<string>();
        using IDisposable cache = AssistantRequestCache.Enter();
        AssistantRequestCache.Current!.BindCommerceScope(new CustomerCommerceScope(
            Guid.NewGuid(),
            CustomerId,
            StoreId,
            Guid.NewGuid(),
            false,
            null,
            [VendorId],
            [BranchId],
            [],
            [],
            new HashSet<string>(StringComparer.Ordinal),
            true));

        using var args = JsonDocument.Parse(
            $$"""{"query":"رب","vendorIds":["{{foreignVendor}}"]}""");
        Result<string> result = await AssistantCatalogSuggest.SearchAsync(
            new FactsCatalog(),
            new FakePricingApi(defaultBranchId: BranchId),
            new FakeEngagementApi(),
            new FakeCustomerApi(),
            new FakeOrderingCartApi(),
            new FakeOrderingPurchaseHistoryApi(),
            new RecordingGateway(),
            args.RootElement,
            new AssistantToolScope(Guid.NewGuid(), CustomerId, StoreId, Guid.NewGuid(), "token"),
            (_, path, _) =>
            {
                paths.Add(path);
                return Task.FromResult(Result.Success("""{"items":[]}"""));
            },
            resolveBrand: null,
            searchPages: 1,
            pageSize: 12,
            perGroupLimit: 4,
            relatedStoreMinSample: 3,
            TestContext.Current.CancellationToken);

        Assert.True(result.IsSuccess);
        Assert.DoesNotContain(paths, path => path.Contains(foreignVendor.ToString("D"), StringComparison.OrdinalIgnoreCase));
        Assert.Empty(paths);
    }

    [Fact]
    public async Task Confirmed_pricing_reuses_cached_audience_without_second_customer_call()
    {
        var customers = new FakeCustomerApi();
        using IDisposable cache = AssistantRequestCache.Enter();
        AssistantRequestCache.Current!.BindCommerceScope(new CustomerCommerceScope(
            Guid.NewGuid(),
            CustomerId,
            StoreId,
            Guid.NewGuid(),
            false,
            null,
            [VendorId],
            [BranchId],
            [Guid.Parse("aaaaaaaa-aaaa-aaaa-aaaa-aaaaaaaaaa01")],
            [Guid.Parse("aaaaaaaa-aaaa-aaaa-aaaa-aaaaaaaaaa02")],
            new HashSet<string>(StringComparer.Ordinal),
            true));

        await AssistantConfirmedPricing.ApplyAsync(
            new RecordingEngagementApi(),
            customers,
            new FactsCatalog(),
            CustomerId,
            StoreId,
            Guid.NewGuid(),
            [new(ProductId, "رب", null, 1000m, true)],
            new Dictionary<Guid, int> { [ProductId] = 1 },
            TestContext.Current.CancellationToken);

        Assert.Equal(0, customers.AudienceCalls);
    }

    [Fact]
    public async Task Tool_execution_records_assistant_tool_execution_stage()
    {
        using IDisposable cache = AssistantRequestCache.Enter();
        AssistantToolRegistry registry = CreateRegistry(new RecordingGateway(), new FakeOrderingCartApi());
        await registry.ExecuteAsync(
            "get_cart",
            "{}",
            Allowed("get_cart", "سبد را نشان بده"),
            TestContext.Current.CancellationToken);

        Assert.True(AssistantRequestCache.Current!.Stages.ContainsKey("assistant.tool.execution"));
        Assert.True(AssistantRequestCache.Current.Stages.ContainsKey("assistant.cart.read"));
    }

    [Fact]
    public async Task Credit_terms_use_finance_api_not_http()
    {
        var http = new RecordingGateway();
        AssistantToolRegistry registry = CreateRegistry(http, new FakeOrderingCartApi());
        Result<AssistantToolResult> result = await registry.ExecuteAsync(
            "get_credit_terms",
            "{}",
            Allowed("get_credit_terms", "شرایط اعتبار من چیست؟"),
            TestContext.Current.CancellationToken);

        Assert.True(result.IsSuccess);
        Assert.DoesNotContain(http.Paths, path => path.Contains("credit-accounts", StringComparison.OrdinalIgnoreCase));
        using var document = JsonDocument.Parse(result.Value.ResultJson);
        Assert.Equal(800, document.RootElement.GetProperty("availableMinorUnits").GetInt64());
    }

    [Fact]
    public async Task Fill_shelf_from_shown_list_revalidates_catalog_instead_of_inventing_discount()
    {
        var http = new RecordingGateway();
        var ordering = new FakeOrderingCartApi(CartJson());
        AssistantToolRegistry registry = CreateRegistry(http, ordering);
        AssistantToolScope scope = Allowed("fill_shelf_from_filters", "قفسه را پر کن") with
        {
            ShownProductIds = [ProductId]
        };

        await registry.ExecuteAsync(
            "fill_shelf_from_filters",
            """{"quantity":1,"unit":"piece"}""",
            scope,
            TestContext.Current.CancellationToken);

        Assert.Contains(http.Paths, path => path.Contains("catalog/products/by-ids", StringComparison.OrdinalIgnoreCase));
        Assert.DoesNotContain(
            http.Paths,
            path => path.Contains("searchTerm=", StringComparison.OrdinalIgnoreCase));
    }

    [Fact]
    public void Checkout_endpoints_require_customer_checkout_write()
    {
        string presentation = Path.GetFullPath(Path.Combine(
            AppContext.BaseDirectory,
            "..", "..", "..", "..", "..", "src", "OrderPro.Modules.Assistant.Presentation"));
        string[] files =
        [
            Path.Combine(presentation, "Checkout", "Commands", "Customer", "PreviewAssistantCheckout.cs"),
            Path.Combine(presentation, "Checkout", "Commands", "Customer", "ConfirmAssistantCheckout.cs"),
            Path.Combine(presentation, "Checkout", "Commands", "Mobile", "PreviewMobileCheckout.cs"),
            Path.Combine(presentation, "Checkout", "Commands", "Mobile", "ConfirmMobileCheckout.cs")
        ];
        foreach (string file in files)
        {
            Assert.True(File.Exists(file), file);
            string source = File.ReadAllText(file);
            Assert.True(
                source.Contains("customer-checkout:write", StringComparison.Ordinal)
                || source.Contains("CustomerCheckoutWrite", StringComparison.Ordinal),
                file);
        }
    }

    private static AssistantToolScope Allowed(string tool, string message) =>
        new(
            Guid.NewGuid(),
            CustomerId,
            StoreId,
            Guid.NewGuid(),
            "token",
            Permissions: new HashSet<string>(AssistantToolAccess.Required(tool), StringComparer.Ordinal),
            UserMessage: message);

    private static string CartJson() => JsonSerializer.Serialize(new
    {
        id = CartId,
        customerId = CustomerId,
        storeId = StoreId,
        rowVersion = "rv1",
        items = new[]
        {
            new { productId = ProductId, quantity = 1, vendorBranchId = BranchId }
        },
        vendorBranches = new[]
        {
            new
            {
                vendorBranchId = BranchId,
                vendorId = VendorId,
                subtotalMinorUnits = 1000,
                items = new[]
                {
                    new { productId = ProductId, quantity = 1, vendorBranchId = BranchId }
                }
            }
        }
    });

    private static AssistantToolRegistry CreateRegistry(
        IAssistantHttpGateway http,
        IOrderingCartApi ordering,
        FakeOrderingPurchaseHistoryApi? history = null) =>
        new(
            new FactsCatalog(),
            new FakePricingApi(),
            new FakeEngagementApi(),
            new FakeCustomerApi(),
            ordering,
            new AssistantPurchaseHistoryCache(history ?? new FakeOrderingPurchaseHistoryApi()),
            new OkFinance(),
            http,
            new MemoryStore(),
            new NoopUnitOfWork(),
            DispatchProxy.Create<ISender, UnusedProxy>(),
            new RecordingOutbound());

    private sealed class RecordingEngagementApi : IEngagementPricingApi, IEngagementReservationApi
    {
        private readonly FakeEngagementApi _inner = new();

        public List<EngagementPricePreviewItem> LastItems { get; } = [];

        public Task<IReadOnlyList<EngagementStaleReservation>> ListStaleReservationsAsync(
            DateTime olderThanUtc, int limit, DateTime? afterExpiresAtUtc = null, Guid? afterReservationId = null, CancellationToken cancellationToken = default) =>
            _inner.ListStaleReservationsAsync(olderThanUtc, limit, afterExpiresAtUtc, afterReservationId, cancellationToken);

        public Task<EngagementReservationCommitResult> ReleaseReservationAsync(Guid reservationId, Guid orderId, CancellationToken cancellationToken = default) =>
            _inner.ReleaseReservationAsync(reservationId, orderId, cancellationToken);

        public Task<EngagementReservationCommitResult> CommitReservationAsync(Guid reservationId, Guid orderId, CancellationToken cancellationToken = default) =>
            _inner.CommitReservationAsync(reservationId, orderId, cancellationToken);

        public Task<bool> IsReservationCommittedAsync(Guid reservationId, Guid orderId, CancellationToken cancellationToken = default) =>
            _inner.IsReservationCommittedAsync(reservationId, orderId, cancellationToken);

        public Task<EngagementReservationRecoveryStatus> GetReservationRecoveryStatusAsync(Guid reservationId, Guid orderId, CancellationToken cancellationToken = default) =>
            _inner.GetReservationRecoveryStatusAsync(reservationId, orderId, cancellationToken);

        public Task<IReadOnlyList<EngagementPricePreviewResult>> PreviewProductPricesAsync(
            IReadOnlyList<EngagementPricePreviewItem> items,
            Guid? customerId,
            IReadOnlyList<Guid> customerCategoryIds,
            IReadOnlyList<Guid> storeCategoryIds,
            Guid? vendorId = null,
            CancellationToken cancellationToken = default)
        {
            LastItems.Clear();
            LastItems.AddRange(items);
            return _inner.PreviewProductPricesAsync(items, customerId, customerCategoryIds, storeCategoryIds, vendorId, cancellationToken);
        }

        public Task<EngagementCartPricingResult> PriceCartAsync(
            Guid? customerId, IReadOnlyList<Guid> customerCategoryIds, IReadOnlyList<Guid> storeCategoryIds, IReadOnlyList<string> couponCodes, IReadOnlyList<EngagementCartPriceLine> previewLines, IReadOnlyList<EngagementCartPriceLine> quoteLines, Guid? paymentMethodId = null, CancellationToken cancellationToken = default) =>
            _inner.PriceCartAsync(customerId, customerCategoryIds, storeCategoryIds, couponCodes, previewLines, quoteLines, paymentMethodId, cancellationToken);

        public Task<EngagementCartPricingResult> PreviewCartPricesAsync(
            Guid? customerId, IReadOnlyList<Guid> customerCategoryIds, IReadOnlyList<Guid> storeCategoryIds, IReadOnlyList<EngagementCartPriceLine> lines, CancellationToken cancellationToken = default) =>
            _inner.PreviewCartPricesAsync(customerId, customerCategoryIds, storeCategoryIds, lines, cancellationToken);

        public Task<EngagementCartPricingResult> QuoteCartAsync(
            Guid customerId, IReadOnlyList<Guid> customerCategoryIds, IReadOnlyList<Guid> storeCategoryIds, IReadOnlyList<string> couponCodes, IReadOnlyList<EngagementCartPriceLine> lines, Guid? paymentMethodId = null, CancellationToken cancellationToken = default) =>
            _inner.QuoteCartAsync(customerId, customerCategoryIds, storeCategoryIds, couponCodes, lines, paymentMethodId, cancellationToken);

        public Task<EngagementDiscountReservationResult> ReserveDiscountsAsync(
            Guid orderId, Guid customerId, IReadOnlyList<Guid> customerCategoryIds, IReadOnlyList<Guid> storeCategoryIds, Guid paymentMethodId, IReadOnlyList<string> couponCodes, IReadOnlyList<EngagementCartPriceLine> lines, CancellationToken cancellationToken = default) =>
            _inner.ReserveDiscountsAsync(orderId, customerId, customerCategoryIds, storeCategoryIds, paymentMethodId, couponCodes, lines, cancellationToken);
    }

    private sealed class ScopeCustomers(bool branchFailure = false, CustomerStorefrontAudienceStatus audience = CustomerStorefrontAudienceStatus.Accessible) : ICustomerStoreAccessApi
    {





        public Task<bool> IsStoreAccessibleAsync(Guid userId, Guid customerId, Guid storeId, CancellationToken cancellationToken = default) =>
            Task.FromResult(true);

        public Task<Result<IReadOnlyList<CustomerOrderableBranch>>> GetOrderableBranchesAsync(
            Guid userId,
            Guid customerId,
            Guid storeId,
            bool delegated = false,
            CancellationToken cancellationToken = default) =>
            Task.FromResult(branchFailure
                ? Result.Failure<IReadOnlyList<CustomerOrderableBranch>>(Error.Problem("Customers.OrderableBranchesUnavailable", "unavailable"))
                : Result.Success<IReadOnlyList<CustomerOrderableBranch>>([new CustomerOrderableBranch(BranchId, VendorId)]));

        public Task<CustomerStorefrontAudienceLookup> GetStorefrontAudienceAsync(
            Guid userId,
            Guid customerId,
            Guid storeId,
            CancellationToken cancellationToken = default) =>
            Task.FromResult(new CustomerStorefrontAudienceLookup(
                audience,
                audience == CustomerStorefrontAudienceStatus.Accessible
                    ? new CustomerStorefrontAudience(customerId, storeId, [], [])
                    : null));





    
        Task<bool> ICustomerStoreAccessApi.CanAccessStoreOrderHistoryAsync(
        Guid userId, Guid customerId, Guid storeId, CancellationToken cancellationToken) => throw new NotSupportedException();

        Task<Result<IReadOnlyList<Guid>>> ICustomerStoreAccessApi.GetOrderableVendorBranchIdsAsync(
        Guid userId,
        Guid customerId,
        Guid storeId,
        bool delegated,
        CancellationToken cancellationToken) => throw new NotSupportedException();

        Task<Result> ICustomerStoreAccessApi.EnsurePricingScopeAsync(
        Guid? customerId,
        Guid? storeId,
        Guid userId,
        CancellationToken cancellationToken) => throw new NotSupportedException();

        Task<VendorBranchAccessRequestStatus?> ICustomerStoreAccessApi.GetLatestVendorBranchAccessRequestStatusAsync(
        Guid storeId,
        Guid customerId,
        Guid vendorId,
        CancellationToken cancellationToken) => throw new NotSupportedException();

        Task<bool> ICustomerStoreAccessApi.CanAccessFinancialScopeAsync(
        Guid userId,
        Guid customerId,
        CancellationToken cancellationToken) => throw new NotSupportedException();

        Task<CustomerDiscountAudienceLookup> ICustomerStoreAccessApi.GetDiscountAudienceAsync(
        Guid userId,
        Guid customerId,
        Guid? storeId,
        bool delegated,
        CancellationToken cancellationToken) => throw new NotSupportedException();

        Task<Result<bool>> ICustomerStoreAccessApi.CheckStoreAccessAsync(
        Guid userId, Guid customerId, Guid storeId, CancellationToken cancellationToken) => throw new NotSupportedException();

        Task<Result<bool>> ICustomerStoreAccessApi.ValidateActiveResourceScopeAsync(
        Guid customerId, Guid? storeId, CancellationToken cancellationToken) => throw new NotSupportedException();

        Task<Result<CustomerStorefrontAudience>> ICustomerStoreAccessApi.GetStorefrontAudienceForUserAsync(
        Guid userId, Guid customerId, Guid storeId, CancellationToken cancellationToken) => throw new NotSupportedException();

        Task<Result<CustomerDiscountCategories>> ICustomerStoreAccessApi.GetDiscountCategoriesAsync(
        Guid userId, Guid customerId, Guid? storeId, CancellationToken cancellationToken) => throw new NotSupportedException();

        Task<Result<VendorBranchAccessRequestStatus?>> ICustomerStoreAccessApi.LookupVendorBranchAccessRequestStatusAsync(
        Guid storeId, Guid customerId, Guid vendorId, CancellationToken cancellationToken) => throw new NotSupportedException();
    }

    private sealed class FactsCatalog : ICatalogQueryApi, ICatalogImportApi
    {
        public Task<IReadOnlyList<Guid>> SearchProductIdsAsync(string searchTerm, CancellationToken cancellationToken = default) =>
            Task.FromResult<IReadOnlyList<Guid>>([ProductId]);

        public Task<IReadOnlyList<CatalogProductLookupItem>> LookupProductsAsync(
            IReadOnlyCollection<Guid> productIds,
            CancellationToken cancellationToken = default) =>
            Task.FromResult<IReadOnlyList<CatalogProductLookupItem>>(
                [.. productIds.Select(id => new CatalogProductLookupItem(id, "رب", "sku", 1, 99, 1, 1000m, PiecesPerCarton: 12, VendorId: VendorId))]);

        public Task<Result<IReadOnlyList<CatalogProductDiscountFacts>>> GetProductDiscountFactsManyAsync(
            IReadOnlyList<Guid> productIds,
            Guid customerId,
            Guid storeId,
            Guid userId,
            CancellationToken cancellationToken = default) =>
            Task.FromResult(Result.Success<IReadOnlyList<CatalogProductDiscountFacts>>(
            [
                .. productIds.Select(id => new CatalogProductDiscountFacts(id, "رب", "sku", "عدد", 1, 99, 1, 12, 0m, [], null, null, VendorId))
            ]));

        public Task<Result<CatalogProductDiscountFacts>> GetProductDiscountFactsAsync(
            Guid productId, Guid customerId, Guid storeId, Guid userId, CancellationToken cancellationToken = default) =>
            Task.FromResult(Result.Success(new CatalogProductDiscountFacts(productId, "رب", "sku", "عدد", 1, 99, 1, 12, 0m, [], null, null, VendorId)));

        public Task<ImportCatalogProductsResponse> ImportProductsAsync(ImportCatalogProductsRequest request, CancellationToken cancellationToken = default) =>
            throw new NotSupportedException();

        public Task<ImportCatalogBrandsResponse> ImportBrandsAsync(ImportCatalogBrandsRequest request, CancellationToken cancellationToken = default) =>
            throw new NotSupportedException();

        public Task<ImportCatalogCategoriesResponse> ImportCategoriesAsync(ImportCatalogCategoriesRequest request, CancellationToken cancellationToken = default) =>
            throw new NotSupportedException();

        public Task<ImportCatalogProductCategoriesResponse> ImportProductCategoriesAsync(ImportCatalogProductCategoriesRequest request, CancellationToken cancellationToken = default) =>
            throw new NotSupportedException();
    }

    private sealed class SuggestionOrdering : IOrderingCartApi
    {
        private readonly FakeOrderingCartApi _inner;

        public SuggestionOrdering() => _inner = new FakeOrderingCartApi(CartJson());

        public int SuggestionCalls { get; private set; }

        public Task<Result<string>> ListCartsAsync(Guid actorUserId, Guid storeId, string bearerToken, CancellationToken cancellationToken = default) =>
            _inner.ListCartsAsync(actorUserId, storeId, bearerToken, cancellationToken);

        public Task<Result<string>> AddProductsAsync(Guid actorUserId, Guid customerId, Guid storeId, IReadOnlyList<OrderingCartProductLine> lines, string idempotencyKey, string bearerToken, bool allowPartialStockFailures = false, Guid pricingUserId = default, bool isVisitorSession = false, CancellationToken cancellationToken = default) =>
            _inner.AddProductsAsync(actorUserId, customerId, storeId, lines, idempotencyKey, bearerToken, allowPartialStockFailures, pricingUserId, isVisitorSession, cancellationToken);

        public Task<Result<string>> RemoveCartItemAsync(Guid actorUserId, Guid cartId, Guid itemId, string idempotencyKey, string bearerToken, CancellationToken cancellationToken = default) =>
            _inner.RemoveCartItemAsync(actorUserId, cartId, itemId, idempotencyKey, bearerToken, cancellationToken);

        public Task<Result<string>> GetRecentOrdersAsync(Guid actorUserId, Guid customerId, Guid storeId, int limit, string bearerToken, string? search = null, CancellationToken cancellationToken = default) =>
            _inner.GetRecentOrdersAsync(actorUserId, customerId, storeId, limit, bearerToken, search, cancellationToken);

        public Task<Result<string>> PreviewCheckoutAsync(Guid actorUserId, Guid cartId, string bearerToken, string bodyJson, Guid pricingUserId = default, bool isVisitorSession = false, CancellationToken cancellationToken = default) =>
            _inner.PreviewCheckoutAsync(actorUserId, cartId, bearerToken, bodyJson, pricingUserId, isVisitorSession, cancellationToken);

        public Task<Result<string>> ConfirmCheckoutAsync(Guid actorUserId, Guid orderUserId, Guid cartId, string bearerToken, string bodyJson, Guid? visitId = null, Guid pricingUserId = default, bool isVisitorSession = false, CancellationToken cancellationToken = default) =>
            _inner.ConfirmCheckoutAsync(actorUserId, orderUserId, cartId, bearerToken, bodyJson, visitId, pricingUserId, isVisitorSession, cancellationToken);

        public Task<Result<string>> GetOrderAsync(Guid actorUserId, Guid orderId, Guid customerId, Guid storeId, string bearerToken, CancellationToken cancellationToken = default) =>
            _inner.GetOrderAsync(actorUserId, orderId, customerId, storeId, bearerToken, cancellationToken);

        public Task<Result<string>> ReorderAsync(Guid actorUserId, Guid orderId, Guid storeId, string idempotencyKey, string bearerToken, Guid pricingUserId = default, bool isVisitorSession = false, CancellationToken cancellationToken = default) =>
            _inner.ReorderAsync(actorUserId, orderId, storeId, idempotencyKey, bearerToken, pricingUserId, isVisitorSession, cancellationToken);

        public Task<Result<string>> GetCartDiscountSuggestionsAsync(
            Guid actorUserId, Guid cartId, string bearerToken, Guid pricingUserId = default, bool isVisitorSession = false, Guid? vendorBranchId = null, CancellationToken cancellationToken = default)
        {
            SuggestionCalls++;
            return Task.FromResult(Result.Success("""{"status":"ok","suggestions":[]}"""));
        }
    }

    private sealed class RecordingGateway : IAssistantHttpGateway
    {
        private readonly Dictionary<string, string> _gets = new(StringComparer.OrdinalIgnoreCase);

        public List<string> Paths { get; } = [];

        public void OnGet(string path, string body) => _gets[path] = body;

        public Task<Result<string>> SendAsync(
            string clientName, string method, string path, string bearer, string? jsonBody, CancellationToken cancellationToken)
        {
            Paths.Add(path);
            foreach ((string key, string value) in _gets)
            {
                if (path.Contains(key, StringComparison.OrdinalIgnoreCase))
                {
                    return Task.FromResult(Result.Success(value));
                }
            }

            if (path.Contains("catalog/products", StringComparison.OrdinalIgnoreCase))
            {
                return Task.FromResult(Result.Success($$"""{"items":[{"id":"{{ProductId}}","name":"رب","basePrice":1000}]}"""));
            }

            if (path.Contains("availability", StringComparison.OrdinalIgnoreCase))
            {
                return Task.FromResult(Result.Success($$"""{"items":[{"productId":"{{ProductId}}","available":0}]}"""));
            }

            return Task.FromResult(Result.Success("""{"items":[]}"""));
        }
    }

    private sealed class OkFinance : IFinanceApi
    {
        public Task<Result<FinanceWalletSnapshot>> GetWalletAsync(Guid customerId, Guid userId, CancellationToken cancellationToken = default) =>
            Task.FromResult(Result.Success(new FinanceWalletSnapshot(Guid.NewGuid(), customerId, 59, true)));

        public Task<Result<FinanceCreditSnapshot>> GetCreditAccountAsync(Guid customerId, Guid userId, CancellationToken cancellationToken = default) =>
            Task.FromResult(Result.Success(new FinanceCreditSnapshot(Guid.NewGuid(), customerId, 900, 100, 0, 800)));
    }

    private sealed class MemoryStore : ITestAssistantRepository
    {
        public void AddMemory(CustomerMemory memory)
        {
        }

        public Task<IReadOnlyList<CustomerMemory>> ListCustomerMemoriesAsync(Guid customerId, Guid storeId, DateTime now, CancellationToken cancellationToken) =>
            Task.FromResult<IReadOnlyList<CustomerMemory>>([]);

        public void AddConversation(Conversation conversation) => throw new NotSupportedException();
        public Task<Conversation?> GetConversationAsync(Guid id, CancellationToken cancellationToken) => throw new NotSupportedException();
        public Task<IReadOnlyList<Conversation>> ListConversationsByIdsAsync(IReadOnlyCollection<Guid> ids, CancellationToken cancellationToken) => throw new NotSupportedException();
        public Task<Conversation?> GetOpenConversationAsync(Guid userId, Guid customerId, Guid storeId, CancellationToken cancellationToken) => throw new NotSupportedException();
        public void AddMessage(ConversationMessage message) => throw new NotSupportedException();
        public void AddTurn(AgentTurn turn) => throw new NotSupportedException();
        public Task<AgentTurn?> GetTurnAsync(Guid id, CancellationToken cancellationToken) => throw new NotSupportedException();
        public Task<AgentTurn?> GetTurnByRequestIdAsync(Guid conversationId, string requestId, CancellationToken cancellationToken) => throw new NotSupportedException();
        public Task<CustomerMemory?> GetMemoryAsync(Guid id, CancellationToken cancellationToken) => throw new NotSupportedException();
        public Task<IReadOnlyList<CustomerMemory>> ListActiveMemoriesAsync(Guid customerId, Guid storeId, DateTime now, int limit, CancellationToken cancellationToken) => throw new NotSupportedException();
        public void RemoveMemory(CustomerMemory memory) => throw new NotSupportedException();
        public Task<AgentTurn?> GetProcessingTurnAsync(Guid conversationId, CancellationToken cancellationToken) => throw new NotSupportedException();
        public void AddCheckoutPreview(CheckoutPreview preview) => throw new NotSupportedException();
        public Task<CheckoutPreview?> GetCheckoutPreviewByTokenAsync(string token, CancellationToken cancellationToken) => throw new NotSupportedException();
        public Task<(IReadOnlyList<Conversation> Items, int Total)> SearchConversationsAsync(int page, int pageSize, Guid? userId, Guid? customerId, Guid? storeId, ConversationStatus? status, string? searchTerm, IReadOnlyCollection<Guid> matchedCustomerIds, IReadOnlyCollection<Guid> matchedUserIds, IReadOnlyCollection<Guid> matchedStoreIds, CancellationToken cancellationToken) => throw new NotSupportedException();
        public Task<(IReadOnlyList<CustomerMemory> Items, int Total)> SearchMemoriesAsync(int page, int pageSize, Guid? customerId, Guid? storeId, MemoryStatus? status, string? searchTerm, IReadOnlyCollection<Guid> matchedCustomerIds, IReadOnlyCollection<Guid> matchedStoreIds, IReadOnlyCollection<Guid> matchedUserIds, CancellationToken cancellationToken) => throw new NotSupportedException();
        public Task<(IReadOnlyList<AgentTurn> Items, int Total)> SearchTurnsAsync(int page, int pageSize, Guid? conversationId, TurnStatus? status, string? searchTerm, CancellationToken cancellationToken) => throw new NotSupportedException();
        public Task<(IReadOnlyList<ConversationMessage> Items, int Total)> SearchMessagesAsync(int page, int pageSize, Guid? conversationId, MessageRole? role, string? toolName, string? searchTerm, CancellationToken cancellationToken) => throw new NotSupportedException();
        public Task<IReadOnlyList<ConversationMessage>> ListMessagesForConversationAsync(Guid conversationId, int limit, CancellationToken cancellationToken) => throw new NotSupportedException();
        public Task<IReadOnlyList<AgentTurn>> ListTurnsForConversationAsync(Guid conversationId, CancellationToken cancellationToken) => throw new NotSupportedException();
        public Task<IReadOnlyList<AgentTurn>> ListOrphanedTurnsAsync(DateTime olderThanUtc, int limit, CancellationToken cancellationToken) => throw new NotSupportedException();
        public Task<IReadOnlyList<Conversation>> ListStaleLeasedConversationsAsync(DateTime olderThanUtc, int limit, CancellationToken cancellationToken) => throw new NotSupportedException();
        public Task<int> PurgeClosedConversationsAsync(DateTime olderThanUtc, CancellationToken cancellationToken) => throw new NotSupportedException();
        public Task<int> PurgeRejectedMemoriesAsync(DateTime olderThanUtc, CancellationToken cancellationToken) => throw new NotSupportedException();
        public Task<int> PurgeToolMessagesAsync(DateTime olderThanUtc, CancellationToken cancellationToken) => throw new NotSupportedException();
    }

    private sealed class NoopUnitOfWork : IUnitOfWork
    {
        public Task SaveChangesAsync(CancellationToken cancellationToken = default) => Task.CompletedTask;
    }

    private sealed class RecordingOutbound : IAssistantOutbound
    {
        public Task<Result> NotifyOrderPlacedAsync(Guid userId, string ordersText, string bearer, CancellationToken cancellationToken) =>
            Task.FromResult(Result.Success());

        public Task<Result> NotifyVisitFollowupAsync(Guid userId, string templateKey, string bearer, CancellationToken cancellationToken) =>
            Task.FromResult(Result.Success());
    }

#pragma warning disable CA1515
    public class UnusedProxy : DispatchProxy
#pragma warning restore CA1515
    {
        protected override object? Invoke(MethodInfo? targetMethod, object?[]? args) =>
            throw new InvalidOperationException(targetMethod?.Name);
    }
}
