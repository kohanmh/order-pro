using System.Reflection;
using System.Text.Json;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.Assistant.Application.Abstractions.Catalog;
using OrderPro.Modules.Assistant.Application.Abstractions.Data;
using OrderPro.Modules.Assistant.Application.Abstractions.Http;
using OrderPro.Modules.Assistant.Application.Abstractions.Safety;
using OrderPro.Modules.Assistant.Application.Abstractions.Tools;
using OrderPro.Modules.Assistant.Application.Assistant;
using OrderPro.Modules.Assistant.Application.Ordering;
using OrderPro.Modules.Assistant.Application.Tools;
using OrderPro.Modules.Assistant.Domain;
using OrderPro.Modules.Assistant.UnitTests.Fakes;
using OrderPro.Modules.Catalog.PublicApi;
using OrderPro.Modules.Customers.PublicApi;
using OrderPro.Modules.Engagement.PublicApi;
using OrderPro.Modules.Finance.PublicApi;
using OrderPro.Modules.Ordering.PublicApi;
using OrderPro.Modules.Pricing.PublicApi;
using MediatR;

namespace OrderPro.Modules.Assistant.UnitTests.Assistant;

public sealed class AssistantPhase8ParityTests
{
    private static readonly Guid OilId = Guid.Parse("aaaaaaaa-aaaa-aaaa-aaaa-aaaaaaaaaaaa");
    private static readonly Guid SolidId = Guid.Parse("bbbbbbbb-bbbb-bbbb-bbbb-bbbbbbbbbbbb");
    private static readonly Guid ShampooId = Guid.Parse("cccccccc-cccc-cccc-cccc-cccccccccccc");
    private static readonly Guid SoapId = Guid.Parse("dddddddd-dddd-dddd-dddd-dddddddddddd");
    private static readonly Guid CustomerId = Guid.Parse("11111111-1111-1111-1111-111111111111");
    private static readonly Guid StoreId = Guid.Parse("22222222-2222-2222-2222-222222222222");
    private static readonly Guid BranchId = Guid.Parse("eeeeeeee-eeee-eeee-eeee-eeeeeeeeeeee");
    private static readonly Guid VendorProductId = Guid.Parse("f1111111-1111-1111-1111-111111111111");

    [Theory]
    [InlineData("فعلاً نمی‌خواهم رب اضافه کنی")]
    [InlineData("رب اضافه کن ولی الان نه")]
    public void Deferred_or_denied_add_does_not_grant_cart_write(string message)
    {
        Assert.False(AssistantToolConsent.Allows("add_to_cart", message, [], false));
    }

    [Fact]
    public void Add_schema_converts_carton_with_pieces_per_carton()
    {
        AssistantToolRegistry registry = CreateRegistry(new FakeOrderingCartApi(), new SilentHttp());
        string schema = JsonSerializer.Serialize(registry.Schemas);
        int add = schema.IndexOf("add_to_cart", StringComparison.Ordinal);
        Assert.True(add >= 0);
        string slice = schema[add..Math.Min(schema.Length, add + 700)];
        Assert.Contains("PiecesPerCarton", slice, StringComparison.Ordinal);
        Assert.DoesNotContain("pack size", slice, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public async Task Denied_add_does_not_call_the_cart_command()
    {
        var ordering = new FakeOrderingCartApi(EmptyCart());
        AssistantToolRegistry registry = CreateRegistry(ordering, new AvailabilityHttp(new Dictionary<Guid, decimal> { [OilId] = 100m }));
        Result<AssistantToolResult> result = await registry.ExecuteAsync(
            "add_to_cart",
            $$"""{"product_id":"{{OilId}}","quantity":1,"unit":"carton"}""",
            Scope("رب اضافه کن ولی الان نه"),
            TestContext.Current.CancellationToken);

        Assert.True(result.IsSuccess);
        Assert.False(result.Value.Success);
        Assert.Equal(0, ordering.AddCalls);
    }

    [Fact]
    public async Task Missing_quantity_uses_the_first_allowed_quantity()
    {
        var ordering = new FakeOrderingCartApi(EmptyCart());
        var catalog = new PackCatalog(OilId, "روغن مایع", minOrder: 12, packSize: 6, piecesPerCarton: 12);
        Result<string> added = await AssistantCartPurchase.AddPreparedAsync(
            catalog,
            Pricing(),
            ordering,
            new AvailabilityHttp(new Dictionary<Guid, decimal> { [OilId] = 100m }),
            [(OilId, 0m, AssistantQuantityUnit.Piece)],
            Scope("این کالا را اضافه کن", [OilId]),
            "idem-first",
            onlyAvailable: false,
            TestContext.Current.CancellationToken);

        Assert.True(added.IsSuccess);
        Assert.NotNull(ordering.LastLines);
        Assert.Equal(12, Assert.Single(ordering.LastLines).Quantity);
    }

    [Fact]
    public async Task Cart_quantity_increase_alone_is_not_line_success()
    {
        var ordering = new DeltaOnlyOrdering(OilId, VendorProductId, BranchId);
        Result<string> added = await AssistantCartPurchase.AddPreparedAsync(
            new PackCatalog(OilId, "روغن مایع", 1, 1, 12),
            Pricing(),
            ordering,
            new AvailabilityHttp(new Dictionary<Guid, decimal> { [OilId] = 100m }),
            [(OilId, 1m, AssistantQuantityUnit.Carton)],
            Scope("این کالا را اضافه کن", [OilId]),
            "idem-delta",
            onlyAvailable: false,
            TestContext.Current.CancellationToken);

        Assert.True(added.IsSuccess);
        Assert.Contains("\"status\":\"unknown\"", added.Value, StringComparison.Ordinal);
        Assert.DoesNotContain("\"status\":\"added\"", added.Value, StringComparison.Ordinal);
        Assert.DoesNotContain("\"success\":true", added.Value, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Timeout_after_cart_write_stays_unknown_and_retry_reuses_the_operation_key()
    {
        var ordering = new TimeoutThenReplayOrdering();
        Result<string> first = await AssistantCartPurchase.AddPreparedAsync(
            new PackCatalog(OilId, "روغن مایع", 1, 1, 12),
            Pricing(),
            ordering,
            new AvailabilityHttp(new Dictionary<Guid, decimal> { [OilId] = 100m }),
            [(OilId, 1m, AssistantQuantityUnit.Carton)],
            Scope("این کالا را اضافه کن", [OilId]),
            "idem-timeout",
            onlyAvailable: false,
            TestContext.Current.CancellationToken);
        Result<string> retry = await AssistantCartPurchase.AddPreparedAsync(
            new PackCatalog(OilId, "روغن مایع", 1, 1, 12),
            Pricing(),
            ordering,
            new AvailabilityHttp(new Dictionary<Guid, decimal> { [OilId] = 100m }),
            [(OilId, 1m, AssistantQuantityUnit.Carton)],
            Scope("این کالا را اضافه کن", [OilId]),
            "idem-timeout",
            onlyAvailable: false,
            TestContext.Current.CancellationToken);

        Assert.True(first.IsSuccess);
        Assert.Contains("\"status\":\"unknown\"", first.Value, StringComparison.Ordinal);
        Assert.DoesNotContain("\"success\":true", first.Value, StringComparison.Ordinal);
        Assert.True(retry.IsSuccess);
        Assert.Contains("\"status\":\"duplicate\"", retry.Value, StringComparison.Ordinal);
        Assert.Equal(2, ordering.AddCalls);
        Assert.Equal(["idem-timeout", "idem-timeout"], ordering.Keys);
        Assert.Equal(1, ordering.AppliedEffects);
    }

    [Fact]
    public async Task Changed_store_is_sent_to_the_ordering_cart_command()
    {
        var otherStore = Guid.Parse("99999999-9999-9999-9999-999999999999");
        var ordering = new StoreRecordingOrdering();
        AssistantToolScope scope = Scope("این کالا را اضافه کن", [OilId]) with { StoreId = otherStore };
        Result<string> added = await AssistantCartPurchase.AddPreparedAsync(
            new PackCatalog(OilId, "روغن مایع", 1, 1, 12),
            Pricing(),
            ordering,
            new AvailabilityHttp(new Dictionary<Guid, decimal> { [OilId] = 100m }),
            [(OilId, 1m, AssistantQuantityUnit.Piece)],
            scope,
            "idem-store",
            onlyAvailable: false,
            TestContext.Current.CancellationToken);

        Assert.True(added.IsSuccess);
        Assert.Equal(otherStore, ordering.LastStoreId);
        Assert.Equal(1, ordering.AddCalls);
    }

    [Fact]
    public void Unavailable_or_incomplete_payload_is_not_success()
    {
        Assert.False(AssistantToolRegistry.ReadSuccess("get_wallet_and_credit", """{"status":"unavailable"}"""));
        Assert.False(AssistantToolRegistry.ReadSuccess("search_products", """{"success":true,"items":[]}"""));
        Assert.False(AssistantToolRegistry.ReadSuccess("get_order_status", """{"status":"failed"}"""));
    }

    [Fact]
    public async Task Liquid_oil_request_does_not_return_solid_oil()
    {
        Result<string> suggested = await SearchAsync(
            "روغن مایع",
            [
                (OilId, "روغن مایع"),
                (SolidId, "روغن جامد")
            ],
            new Dictionary<Guid, decimal> { [OilId] = 50m, [SolidId] = 50m });

        Assert.True(suggested.IsSuccess);
        Assert.Contains(OilId.ToString(), suggested.Value, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain(SolidId.ToString(), suggested.Value, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public async Task Shampoo_request_does_not_return_an_unrelated_product()
    {
        Result<string> suggested = await SearchAsync(
            "شامپو",
            [
                (ShampooId, "شامپو گیاهی"),
                (SoapId, "صابون")
            ],
            new Dictionary<Guid, decimal> { [ShampooId] = 50m, [SoapId] = 50m });

        Assert.True(suggested.IsSuccess);
        Assert.Contains(ShampooId.ToString(), suggested.Value, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain(SoapId.ToString(), suggested.Value, StringComparison.OrdinalIgnoreCase);
    }

    private static async Task<Result<string>> SearchAsync(
        string query,
        (Guid Id, string Name)[] products,
        Dictionary<Guid, decimal> stock)
    {
        var catalog = new SearchCatalog(products);
        using var args = JsonDocument.Parse($$"""{"query":"{{query}}","limit":4}""");
        return await AssistantCatalogSuggest.SearchAsync(
            catalog,
            Pricing(),
            new FakeEngagementApi(),
            new FakeCustomerApi(),
            new FakeOrderingCartApi(EmptyCart()),
            new FakeOrderingPurchaseHistoryApi(),
            new AvailabilityHttp(stock),
            args.RootElement,
            Scope("جستجو"),
            (_, path, _) =>
            {
                string json = JsonSerializer.Serialize(new
                {
                    items = products.Select(item => new { id = item.Id, name = item.Name, basePrice = 1000m })
                });
                return Task.FromResult(Result.Success(json));
            },
            resolveBrand: null,
            searchPages: 1,
            pageSize: 24,
            perGroupLimit: 4,
            relatedStoreMinSample: 3,
            TestContext.Current.CancellationToken);
    }

    private static FakePricingApi Pricing() =>
        new(defaultBranchId: BranchId)
        {
            VendorProductFor = _ => VendorProductId
        };

    private static AssistantToolScope Scope(string message, Guid[]? shown = null) =>
        new(
            Guid.NewGuid(),
            CustomerId,
            StoreId,
            Guid.NewGuid(),
            "token",
            shown,
            shown,
            new HashSet<string>(StringComparer.Ordinal)
            {
                AssistantToolAccess.CustomerAssistantWrite,
                AssistantToolAccess.CustomerCartsWrite,
                AssistantToolAccess.CustomerCatalogRead
            },
            message);

    private static string EmptyCart() =>
        $$"""{"id":"33333333-3333-3333-3333-333333333333","customerId":"{{CustomerId}}","vendorBranches":[]}""";

    private static AssistantToolRegistry CreateRegistry(IOrderingCartApi ordering, IAssistantHttpGateway http) =>
        new(
            new PackCatalog(OilId, "روغن مایع", 1, 1, 12),
            Pricing(),
            new FakeEngagementApi(),
            new FakeCustomerApi(),
            ordering,
            new AssistantPurchaseHistoryCache(new FakeOrderingPurchaseHistoryApi()),
            DispatchProxy.Create<IFinanceApi, UnusedProxy>(),
            http,
            DispatchProxy.Create<IAssistantRepository, UnusedProxy>(),
            new NoopUnitOfWork(),
            DispatchProxy.Create<ISender, UnusedProxy>(),
            DispatchProxy.Create<IAssistantOutbound, UnusedProxy>());

    private sealed class NoopUnitOfWork : IUnitOfWork
    {
        public Task<int> SaveChangesAsync(CancellationToken cancellationToken = default) => Task.FromResult(1);
    }

#pragma warning disable CA1515
    public class UnusedProxy : DispatchProxy
#pragma warning restore CA1515
    {
        protected override object? Invoke(MethodInfo? targetMethod, object?[]? args) =>
            throw new InvalidOperationException(targetMethod?.Name);
    }

    private class PackCatalog(Guid catalogProductId, string name, int minOrder, int packSize, int piecesPerCarton) : ICatalogApi
    {
        public Task<IReadOnlyList<Guid>> SearchProductIdsAsync(string searchTerm, CancellationToken cancellationToken = default) =>
            Task.FromResult<IReadOnlyList<Guid>>([catalogProductId]);

        public virtual Task<IReadOnlyList<CatalogProductLookupItem>> LookupProductsAsync(
            IReadOnlyCollection<Guid> productIds,
            CancellationToken cancellationToken = default) =>
            Task.FromResult<IReadOnlyList<CatalogProductLookupItem>>(
                [.. productIds.Where(id => id == catalogProductId).Select(id => new CatalogProductLookupItem(
                    id, name, "sku", minOrder, 999, packSize, 1000m, PiecesPerCarton: piecesPerCarton))]);

        public virtual Task<Result<IReadOnlyList<CatalogProductDiscountFacts>>> GetProductDiscountFactsManyAsync(
            IReadOnlyList<Guid> productIds,
            Guid customerId,
            Guid storeId,
            Guid userId,
            CancellationToken cancellationToken = default) =>
            Task.FromResult(Result.Success<IReadOnlyList<CatalogProductDiscountFacts>>(
                [.. productIds.Where(id => id == catalogProductId).Select(id => new CatalogProductDiscountFacts(
                    id, name, "sku", "عدد", minOrder, 999, packSize, piecesPerCarton, 0m, [], null, null))]));

        public Task<Result<CatalogProductDiscountFacts>> GetProductDiscountFactsAsync(
            Guid productId,
            Guid customerId,
            Guid storeId,
            Guid userId,
            CancellationToken cancellationToken = default) =>
            productId == catalogProductId
                ? Task.FromResult(Result.Success(new CatalogProductDiscountFacts(
                    productId, name, "sku", "عدد", minOrder, 999, packSize, piecesPerCarton, 0m, [], null, null)))
                : Task.FromResult(Result.Failure<CatalogProductDiscountFacts>(Error.NotFound("Catalog.Product", productId.ToString("D"))));

        public Task<ImportCatalogProductsResponse> ImportProductsAsync(ImportCatalogProductsRequest request, CancellationToken cancellationToken = default) =>
            throw new NotSupportedException();

        public Task<ImportCatalogBrandsResponse> ImportBrandsAsync(ImportCatalogBrandsRequest request, CancellationToken cancellationToken = default) =>
            throw new NotSupportedException();

        public Task<ImportCatalogCategoriesResponse> ImportCategoriesAsync(ImportCatalogCategoriesRequest request, CancellationToken cancellationToken = default) =>
            throw new NotSupportedException();

        public Task<ImportCatalogProductCategoriesResponse> ImportProductCategoriesAsync(ImportCatalogProductCategoriesRequest request, CancellationToken cancellationToken = default) =>
            throw new NotSupportedException();
    }

    private sealed class SearchCatalog((Guid Id, string Name)[] products) : PackCatalog(products[0].Id, products[0].Name, 1, 1, 12)
    {
        public override Task<IReadOnlyList<CatalogProductLookupItem>> LookupProductsAsync(
            IReadOnlyCollection<Guid> productIds,
            CancellationToken cancellationToken = default) =>
            Task.FromResult<IReadOnlyList<CatalogProductLookupItem>>(
                [.. products.Where(item => productIds.Contains(item.Id)).Select(item => new CatalogProductLookupItem(
                    item.Id, item.Name, "sku", 1, 999, 1, 1000m, PiecesPerCarton: 12))]);

        public override Task<Result<IReadOnlyList<CatalogProductDiscountFacts>>> GetProductDiscountFactsManyAsync(
            IReadOnlyList<Guid> productIds,
            Guid customerId,
            Guid storeId,
            Guid userId,
            CancellationToken cancellationToken = default)
        {
            Dictionary<Guid, string> names = products.ToDictionary(item => item.Id, item => item.Name);
            return Task.FromResult(Result.Success<IReadOnlyList<CatalogProductDiscountFacts>>(
                [.. productIds.Where(names.ContainsKey).Select(id => new CatalogProductDiscountFacts(
                    id, names[id], "sku", "عدد", 1, 999, 1, 12, 0m, [], null, null))]));
        }
    }

    private sealed class SilentHttp : IAssistantHttpGateway
    {
        public Task<Result<string>> SendAsync(
            string clientName,
            string method,
            string path,
            string bearer,
            string? jsonBody,
            CancellationToken cancellationToken) =>
            Task.FromResult(Result.Failure<string>(Error.Problem("Assistant.DependencyUnavailable", "unused")));
    }

    private sealed class AvailabilityHttp(IReadOnlyDictionary<Guid, decimal> available) : IAssistantHttpGateway
    {
        public Task<Result<string>> SendAsync(
            string clientName,
            string method,
            string path,
            string bearer,
            string? jsonBody,
            CancellationToken cancellationToken)
        {
            if (!path.Contains("products/availability", StringComparison.OrdinalIgnoreCase))
            {
                return Task.FromResult(Result.Failure<string>(Error.Problem("Assistant.DependencyUnavailable", "unused")));
            }

            string json = JsonSerializer.Serialize(new
            {
                items = available.Select(pair => new { productId = pair.Key, available = pair.Value })
            });
            return Task.FromResult(Result.Success(json));
        }
    }

    private sealed class DeltaOnlyOrdering(Guid productId, Guid vendorProductId, Guid branchId) : IOrderingCartApi
    {
        private int _lists;

        public Task<Result<string>> ListCartsAsync(Guid actorUserId, Guid storeId, string bearerToken, CancellationToken cancellationToken = default)
        {
            _lists++;
            if (_lists == 1)
            {
                return Task.FromResult(Result.Success(
                    $$"""{"id":"33333333-3333-3333-3333-333333333333","customerId":"{{CustomerId}}","vendorBranches":[]}"""));
            }

            string cart = "{\"id\":\"33333333-3333-3333-3333-333333333333\",\"customerId\":\"" + CustomerId
                + "\",\"rowVersion\":\"rv-2\",\"vendorBranches\":[{\"vendorBranchId\":\"" + branchId
                + "\",\"items\":[{\"quantity\":12,\"vendorProductId\":\"" + vendorProductId
                + "\",\"product\":{\"id\":\"" + productId + "\",\"name\":\"oil\"}}]}]}";
            return Task.FromResult(Result.Success(cart));
        }

        public Task<Result<string>> AddProductsAsync(
            Guid actorUserId,
            Guid customerId,
            Guid storeId,
            IReadOnlyList<OrderingCartProductLine> lines,
            string idempotencyKey,
            string bearerToken,
            bool allowPartialStockFailures = false,
            Guid pricingUserId = default,
            bool isVisitorSession = false,
            CancellationToken cancellationToken = default) =>
            Task.FromResult(Result.Success("""{"cartId":"33333333-3333-3333-3333-333333333333","success":true}"""));

        public Task<Result<string>> RemoveCartItemAsync(Guid actorUserId, Guid cartId, Guid itemId, string idempotencyKey, string bearerToken, CancellationToken cancellationToken = default) =>
            throw new NotSupportedException();

        public Task<Result<string>> GetRecentOrdersAsync(Guid actorUserId, Guid customerId, Guid storeId, int limit, string bearerToken, string? search = null, CancellationToken cancellationToken = default) =>
            throw new NotSupportedException();

        public Task<Result<string>> PreviewCheckoutAsync(Guid actorUserId, Guid cartId, string bearerToken, string bodyJson, Guid pricingUserId = default, bool isVisitorSession = false, CancellationToken cancellationToken = default) =>
            throw new NotSupportedException();

        public Task<Result<string>> ConfirmCheckoutAsync(Guid actorUserId, Guid orderUserId, Guid cartId, string bearerToken, string bodyJson, Guid? visitId = null, Guid pricingUserId = default, bool isVisitorSession = false, CancellationToken cancellationToken = default) =>
            throw new NotSupportedException();

        public Task<Result<string>> GetOrderAsync(Guid actorUserId, Guid orderId, Guid customerId, Guid storeId, string bearerToken, CancellationToken cancellationToken = default) =>
            throw new NotSupportedException();

        public Task<Result<string>> ReorderAsync(Guid actorUserId, Guid orderId, Guid storeId, string idempotencyKey, string bearerToken, Guid pricingUserId = default, bool isVisitorSession = false, CancellationToken cancellationToken = default) =>
            throw new NotSupportedException();

        public Task<Result<string>> GetCartDiscountSuggestionsAsync(Guid actorUserId, Guid cartId, string bearerToken, Guid pricingUserId = default, bool isVisitorSession = false, Guid? vendorBranchId = null, CancellationToken cancellationToken = default) =>
            throw new NotSupportedException();
    }

    private sealed class TimeoutThenReplayOrdering : IOrderingCartApi
    {
        public int AddCalls { get; private set; }
        public int AppliedEffects { get; private set; }
        public List<string> Keys { get; } = [];

        public Task<Result<string>> ListCartsAsync(Guid actorUserId, Guid storeId, string bearerToken, CancellationToken cancellationToken = default) =>
            Task.FromResult(Result.Success(EmptyCart()));

        public Task<Result<string>> AddProductsAsync(
            Guid actorUserId,
            Guid customerId,
            Guid storeId,
            IReadOnlyList<OrderingCartProductLine> lines,
            string idempotencyKey,
            string bearerToken,
            bool allowPartialStockFailures = false,
            Guid pricingUserId = default,
            bool isVisitorSession = false,
            CancellationToken cancellationToken = default)
        {
            AddCalls++;
            Keys.Add(idempotencyKey);
            if (AddCalls == 1)
            {
                AppliedEffects++;
                return Task.FromResult(Result.Failure<string>(Error.Problem("Ordering.Timeout", "timeout")));
            }

            string json = JsonSerializer.Serialize(new
            {
                cartId = Guid.Parse("33333333-3333-3333-3333-333333333333"),
                replayed = true,
                added = lines.Select(line => new { productId = line.ProductId, quantity = line.Quantity }),
                skipped = Array.Empty<object>()
            });
            return Task.FromResult(Result.Success(json));
        }

        public Task<Result<string>> RemoveCartItemAsync(Guid actorUserId, Guid cartId, Guid itemId, string idempotencyKey, string bearerToken, CancellationToken cancellationToken = default) =>
            throw new NotSupportedException();

        public Task<Result<string>> GetRecentOrdersAsync(Guid actorUserId, Guid customerId, Guid storeId, int limit, string bearerToken, string? search = null, CancellationToken cancellationToken = default) =>
            throw new NotSupportedException();

        public Task<Result<string>> PreviewCheckoutAsync(Guid actorUserId, Guid cartId, string bearerToken, string bodyJson, Guid pricingUserId = default, bool isVisitorSession = false, CancellationToken cancellationToken = default) =>
            throw new NotSupportedException();

        public Task<Result<string>> ConfirmCheckoutAsync(Guid actorUserId, Guid orderUserId, Guid cartId, string bearerToken, string bodyJson, Guid? visitId = null, Guid pricingUserId = default, bool isVisitorSession = false, CancellationToken cancellationToken = default) =>
            throw new NotSupportedException();

        public Task<Result<string>> GetOrderAsync(Guid actorUserId, Guid orderId, Guid customerId, Guid storeId, string bearerToken, CancellationToken cancellationToken = default) =>
            throw new NotSupportedException();

        public Task<Result<string>> ReorderAsync(Guid actorUserId, Guid orderId, Guid storeId, string idempotencyKey, string bearerToken, Guid pricingUserId = default, bool isVisitorSession = false, CancellationToken cancellationToken = default) =>
            throw new NotSupportedException();

        public Task<Result<string>> GetCartDiscountSuggestionsAsync(Guid actorUserId, Guid cartId, string bearerToken, Guid pricingUserId = default, bool isVisitorSession = false, Guid? vendorBranchId = null, CancellationToken cancellationToken = default) =>
            throw new NotSupportedException();
    }

    private sealed class StoreRecordingOrdering : IOrderingCartApi
    {
        public int AddCalls { get; private set; }
        public Guid LastStoreId { get; private set; }

        public Task<Result<string>> ListCartsAsync(Guid actorUserId, Guid storeId, string bearerToken, CancellationToken cancellationToken = default) =>
            Task.FromResult(Result.Success(EmptyCart()));

        public Task<Result<string>> AddProductsAsync(
            Guid actorUserId,
            Guid customerId,
            Guid storeId,
            IReadOnlyList<OrderingCartProductLine> lines,
            string idempotencyKey,
            string bearerToken,
            bool allowPartialStockFailures = false,
            Guid pricingUserId = default,
            bool isVisitorSession = false,
            CancellationToken cancellationToken = default)
        {
            AddCalls++;
            LastStoreId = storeId;
            string json = JsonSerializer.Serialize(new
            {
                added = lines.Select(line => new { productId = line.ProductId, quantity = line.Quantity }),
                skipped = Array.Empty<object>(),
                replayed = false
            });
            return Task.FromResult(Result.Success(json));
        }

        public Task<Result<string>> RemoveCartItemAsync(Guid actorUserId, Guid cartId, Guid itemId, string idempotencyKey, string bearerToken, CancellationToken cancellationToken = default) =>
            throw new NotSupportedException();

        public Task<Result<string>> GetRecentOrdersAsync(Guid actorUserId, Guid customerId, Guid storeId, int limit, string bearerToken, string? search = null, CancellationToken cancellationToken = default) =>
            throw new NotSupportedException();

        public Task<Result<string>> PreviewCheckoutAsync(Guid actorUserId, Guid cartId, string bearerToken, string bodyJson, Guid pricingUserId = default, bool isVisitorSession = false, CancellationToken cancellationToken = default) =>
            throw new NotSupportedException();

        public Task<Result<string>> ConfirmCheckoutAsync(Guid actorUserId, Guid orderUserId, Guid cartId, string bearerToken, string bodyJson, Guid? visitId = null, Guid pricingUserId = default, bool isVisitorSession = false, CancellationToken cancellationToken = default) =>
            throw new NotSupportedException();

        public Task<Result<string>> GetOrderAsync(Guid actorUserId, Guid orderId, Guid customerId, Guid storeId, string bearerToken, CancellationToken cancellationToken = default) =>
            throw new NotSupportedException();

        public Task<Result<string>> ReorderAsync(Guid actorUserId, Guid orderId, Guid storeId, string idempotencyKey, string bearerToken, Guid pricingUserId = default, bool isVisitorSession = false, CancellationToken cancellationToken = default) =>
            throw new NotSupportedException();

        public Task<Result<string>> GetCartDiscountSuggestionsAsync(Guid actorUserId, Guid cartId, string bearerToken, Guid pricingUserId = default, bool isVisitorSession = false, Guid? vendorBranchId = null, CancellationToken cancellationToken = default) =>
            throw new NotSupportedException();
    }
}
