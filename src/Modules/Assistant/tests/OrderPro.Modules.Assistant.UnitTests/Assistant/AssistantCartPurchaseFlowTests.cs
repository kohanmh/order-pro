using System.Text.Json;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.Assistant.Application.Abstractions.Catalog;
using OrderPro.Modules.Assistant.Application.Abstractions.Http;
using OrderPro.Modules.Assistant.Application.Abstractions.Ordering;
using OrderPro.Modules.Assistant.Application.Abstractions.Pricing;
using OrderPro.Modules.Assistant.Application.Abstractions.Tools;
using OrderPro.Modules.Assistant.Application.Assistant;
using OrderPro.Modules.Assistant.Domain;
using OrderPro.Modules.Assistant.Application.Tools;
using OrderPro.Modules.Catalog.PublicApi;

namespace OrderPro.Modules.Assistant.UnitTests.Assistant;

public sealed class AssistantCartPurchaseFlowTests
{
    private static readonly Guid OilId = Guid.Parse("aaaaaaaa-aaaa-aaaa-aaaa-aaaaaaaaaaaa");
    private static readonly Guid PowderId = Guid.Parse("bbbbbbbb-bbbb-bbbb-bbbb-bbbbbbbbbbbb");
    private static readonly Guid MissingId = Guid.Parse("cccccccc-cccc-cccc-cccc-cccccccccccc");
    private static readonly Guid BranchId = Guid.Parse("dddddddd-dddd-dddd-dddd-dddddddddddd");
    private static readonly Guid BranchBId = Guid.Parse("eeeeeeee-eeee-eeee-eeee-eeeeeeeeeeee");
    private static readonly Guid OilVendorProductId = Guid.Parse("f1111111-1111-1111-1111-111111111111");
    private static readonly Guid PowderVendorProductId = Guid.Parse("f2222222-2222-2222-2222-222222222222");
    private static readonly Guid CustomerId = Guid.Parse("11111111-1111-1111-1111-111111111111");
    private static readonly Guid StoreId = Guid.Parse("22222222-2222-2222-2222-222222222222");

    [Fact]
    public async Task Suggest_check_one_carton_then_add_available_sends_base_quantities_12_and_4()
    {
        var catalog = new FakeCatalog();
        var pricing = new FakePricing();
        var ordering = new FakeOrdering(BranchedCartJson());
        var http = new FakeHttp(new Dictionary<Guid, decimal>
        {
            [OilId] = 100m,
            [PowderId] = 100m,
            [MissingId] = 0m
        });
        var scope = new AssistantToolScope(
            Guid.NewGuid(),
            CustomerId,
            StoreId,
            Guid.NewGuid(),
            "token",
            [OilId, PowderId, MissingId],
            [OilId, PowderId]);

        using var checkArgs = JsonDocument.Parse(
            $$"""{"product_ids":["{{OilId}}","{{PowderId}}","{{MissingId}}"],"quantity":1,"unit":"carton"}""");
        Result<string> checkedAvailability = await AssistantCartPurchase.CheckAvailabilityAsync(
            catalog,
            pricing,
            ordering,
            http,
            checkArgs.RootElement,
            scope,
            TestContext.Current.CancellationToken);

        Assert.True(checkedAvailability.IsSuccess);
        Assert.Contains("\"baseQuantity\":12", checkedAvailability.Value, StringComparison.Ordinal);
        Assert.Contains("\"baseQuantity\":4", checkedAvailability.Value, StringComparison.Ordinal);
        Assert.Contains($"\"productId\":\"{MissingId}\"", checkedAvailability.Value, StringComparison.OrdinalIgnoreCase);
        Assert.Equal(1, ordering.GetCartCalls);
        Assert.Equal(1, http.AvailabilityPosts);
        Assert.Equal(0, http.AvailabilityGets);

        Result<string> added = await AssistantCartPurchase.AddPreparedAsync(
            catalog,
            pricing,
            ordering,
            http,
            [
                (OilId, 1m, AssistantQuantityUnit.Carton),
                (PowderId, 1m, AssistantQuantityUnit.Carton),
                (MissingId, 1m, AssistantQuantityUnit.Carton)
            ],
            scope,
            "idem-1",
            onlyAvailable: true,
            TestContext.Current.CancellationToken);

        Assert.True(added.IsSuccess);
        Assert.NotNull(ordering.LastLines);
        Assert.Equal(2, ordering.LastLines.Count);
        Assert.Contains(ordering.LastLines, line => line.ProductId == OilId && line.Quantity == 12);
        Assert.Contains(ordering.LastLines, line => line.ProductId == PowderId && line.Quantity == 4);
        Assert.DoesNotContain(ordering.LastLines, line => line.ProductId == MissingId);
        Assert.True(ordering.AllowPartial);
        Assert.Contains("insufficient_stock", added.Value, StringComparison.OrdinalIgnoreCase);
        Assert.Contains("\"addedQuantity\":12", added.Value, StringComparison.Ordinal);
        Assert.Contains("\"addedQuantity\":4", added.Value, StringComparison.Ordinal);
        Assert.Equal(2, ordering.GetCartCalls);
        Assert.Equal(2, http.AvailabilityPosts);
    }

    [Fact]
    public async Task Check_includes_existing_branched_cart_quantity_and_rejects_final_over_stock()
    {
        var ordering = new FakeOrdering($$"""
            {
              "id":"33333333-3333-3333-3333-333333333333",
              "customerId":"{{CustomerId}}",
              "vendorBranches":[
                {
                  "vendorBranchId":"{{BranchId}}",
                  "items":[
                    {
                      "quantity":8,
                      "vendorProductId":"{{OilVendorProductId}}",
                      "product":{"id":"{{OilId}}","name":"روغن اویلا"}
                    }
                  ]
                }
              ]
            }
            """);
        var http = new FakeHttp(new Dictionary<Guid, decimal> { [OilId] = 19m });
        AssistantToolScope scope = Scope([OilId]);

        using var checkArgs = JsonDocument.Parse(
            $$"""{"product_ids":["{{OilId}}"],"quantity":1,"unit":"carton"}""");
        Result<string> checkedAvailability = await AssistantCartPurchase.CheckAvailabilityAsync(
            new FakeCatalog(),
            new FakePricing(),
            ordering,
            http,
            checkArgs.RootElement,
            scope,
            TestContext.Current.CancellationToken);

        Assert.True(checkedAvailability.IsSuccess);
        Assert.Contains("\"existingCartQuantity\":8", checkedAvailability.Value, StringComparison.Ordinal);
        Assert.Contains("\"requiredQuantity\":20", checkedAvailability.Value, StringComparison.Ordinal);
        Assert.Contains("\"orderable\":false", checkedAvailability.Value, StringComparison.Ordinal);
        Assert.Contains("insufficient_stock", checkedAvailability.Value, StringComparison.Ordinal);
        Assert.Equal(1, ordering.GetCartCalls);
        Assert.Equal(1, http.AvailabilityPosts);

        Result<string> added = await AssistantCartPurchase.AddPreparedAsync(
            new FakeCatalog(),
            new FakePricing(),
            ordering,
            http,
            [(OilId, 1m, AssistantQuantityUnit.Carton)],
            scope,
            "idem-over-stock",
            onlyAvailable: true,
            TestContext.Current.CancellationToken);

        Assert.True(added.IsSuccess);
        Assert.Null(ordering.LastLines);
        Assert.Contains("insufficient_stock", added.Value, StringComparison.Ordinal);
        Assert.Equal(2, ordering.GetCartCalls);
        Assert.Equal(2, http.AvailabilityPosts);
    }

    [Fact]
    public async Task Multi_branch_lines_issue_one_cart_read_and_one_availability_post_per_branch()
    {
        var pricing = new FakePricing(product => product == PowderId ? BranchBId : BranchId);
        var ordering = new FakeOrdering(BranchedCartJson());
        var http = new FakeHttp(new Dictionary<Guid, decimal>
        {
            [OilId] = 100m,
            [PowderId] = 100m
        });
        AssistantToolScope scope = Scope([OilId, PowderId]);

        using var checkArgs = JsonDocument.Parse(
            $$"""{"product_ids":["{{OilId}}","{{PowderId}}"],"quantity":1,"unit":"carton"}""");
        Result<string> checkedAvailability = await AssistantCartPurchase.CheckAvailabilityAsync(
            new FakeCatalog(),
            pricing,
            ordering,
            http,
            checkArgs.RootElement,
            scope,
            TestContext.Current.CancellationToken);

        Assert.True(checkedAvailability.IsSuccess);
        Assert.Equal(1, ordering.GetCartCalls);
        Assert.Equal(2, http.AvailabilityPosts);
        Assert.Contains(BranchId, http.PostedBranchIds);
        Assert.Contains(BranchBId, http.PostedBranchIds);
    }

    [Fact]
    public async Task Cart_read_failure_is_not_treated_as_zero_or_orderable()
    {
        var ordering = new FakeOrdering(Result.Failure<string>(Error.Problem("Ordering.Down", "cart unavailable")));
        var http = new FakeHttp(new Dictionary<Guid, decimal> { [OilId] = 100m });
        AssistantToolScope scope = Scope([OilId]);

        using var checkArgs = JsonDocument.Parse(
            $$"""{"product_ids":["{{OilId}}"],"quantity":1,"unit":"carton"}""");
        Result<string> checkedAvailability = await AssistantCartPurchase.CheckAvailabilityAsync(
            new FakeCatalog(),
            new FakePricing(),
            ordering,
            http,
            checkArgs.RootElement,
            scope,
            TestContext.Current.CancellationToken);

        Assert.True(checkedAvailability.IsSuccess);
        Assert.Contains("cart_read_failed", checkedAvailability.Value, StringComparison.Ordinal);
        Assert.Contains("\"orderable\":false", checkedAvailability.Value, StringComparison.Ordinal);
        Assert.DoesNotContain("\"orderable\":true", checkedAvailability.Value, StringComparison.Ordinal);
        Assert.Equal(0, http.AvailabilityPosts);
    }

    [Fact]
    public async Task Availability_branch_failure_is_not_treated_as_insufficient_stock()
    {
        var ordering = new FakeOrdering(BranchedCartJson());
        var http = new FakeHttp(failBranch: BranchId);
        AssistantToolScope scope = Scope([OilId]);

        using var checkArgs = JsonDocument.Parse(
            $$"""{"product_ids":["{{OilId}}"],"quantity":1,"unit":"carton"}""");
        Result<string> checkedAvailability = await AssistantCartPurchase.CheckAvailabilityAsync(
            new FakeCatalog(),
            new FakePricing(),
            ordering,
            http,
            checkArgs.RootElement,
            scope,
            TestContext.Current.CancellationToken);

        Assert.True(checkedAvailability.IsSuccess);
        Assert.Contains("availability_check_failed", checkedAvailability.Value, StringComparison.Ordinal);
        Assert.DoesNotContain("insufficient_stock", checkedAvailability.Value, StringComparison.Ordinal);
        Assert.Contains("\"orderable\":false", checkedAvailability.Value, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Ordering_rejection_after_check_is_reported_without_false_success()
    {
        var ordering = new FakeOrdering(
            BranchedCartJson(),
            addResult: Result.Success("""{"success":false,"added":[],"skipped":[{"productId":"aaaaaaaa-aaaa-aaaa-aaaa-aaaaaaaaaaaa","reasonCode":"insufficient_stock"}]}"""));
        var http = new FakeHttp(new Dictionary<Guid, decimal> { [OilId] = 100m });
        AssistantToolScope scope = Scope([OilId]);

        Result<string> added = await AssistantCartPurchase.AddPreparedAsync(
            new FakeCatalog(),
            new FakePricing(),
            ordering,
            http,
            [(OilId, 1m, AssistantQuantityUnit.Carton)],
            scope,
            "idem-live-reject",
            onlyAvailable: true,
            TestContext.Current.CancellationToken);

        Assert.True(added.IsSuccess);
        Assert.Contains("\"success\":false", added.Value, StringComparison.Ordinal);
        Assert.Contains("insufficient_stock", added.Value, StringComparison.Ordinal);
        Assert.DoesNotContain("\"status\":\"added\"", added.Value, StringComparison.Ordinal);
        Assert.Equal(1, ordering.AddCalls);
        Assert.Equal("idem-live-reject", ordering.LastIdempotencyKey);
    }

    [Fact]
    public void ParseCartSnapshot_supports_flat_root_items_for_compatibility()
    {
        Result<IReadOnlyList<AssistantCartPurchase.CartLineQuantity>> parsed =
            AssistantCartPurchase.ParseCartSnapshot(
                $$"""{"items":[{"productId":"{{OilId}}","vendorProductId":"{{OilVendorProductId}}","quantity":3}]}""");

        Assert.True(parsed.IsSuccess);
        Assert.Equal(3, AssistantCartPurchase.ReadExistingCartQuantity(
            parsed.Value,
            new AssistantCartPurchase.PreparedLine(
                OilId,
                "روغن",
                AssistantQuantityUnit.Piece,
                1m,
                1,
                BranchId,
                OilVendorProductId,
                null)));
    }

    [Fact]
    public void ParseCartSnapshot_valid_empty_branched_cart_is_zero_existing()
    {
        Result<IReadOnlyList<AssistantCartPurchase.CartLineQuantity>> parsed =
            AssistantCartPurchase.ParseCartSnapshot(
                $$"""{"id":"33333333-3333-3333-3333-333333333333","customerId":"{{CustomerId}}","vendorBranches":[]}""");

        Assert.True(parsed.IsSuccess);
        Assert.Empty(parsed.Value);
        Assert.Equal(0, AssistantCartPurchase.ReadExistingCartQuantity(
            parsed.Value,
            new AssistantCartPurchase.PreparedLine(
                OilId,
                "روغن",
                AssistantQuantityUnit.Piece,
                1m,
                1,
                BranchId,
                OilVendorProductId,
                null)));
    }

    [Theory]
    [InlineData("{}")]
    [InlineData("""{"vendorBranches":{}}""")]
    [InlineData("""{"vendorBranches":[{}]}""")]
    [InlineData("""{"vendorBranches":[{"vendorBranchId":"dddddddd-dddd-dddd-dddd-dddddddddddd"}]}""")]
    [InlineData("""{"vendorBranches":[{"vendorBranchId":"dddddddd-dddd-dddd-dddd-dddddddddddd","items":null}]}""")]
    [InlineData("""{"vendorBranches":[null]}""")]
    [InlineData("""{"vendorBranches":[{"vendorBranchId":"dddddddd-dddd-dddd-dddd-dddddddddddd","items":[{"product":{"id":"aaaaaaaa-aaaa-aaaa-aaaa-aaaaaaaaaaaa"}}]}]}""")]
    [InlineData("""{"vendorBranches":[{"vendorBranchId":"dddddddd-dddd-dddd-dddd-dddddddddddd","items":[{"product":{"id":"aaaaaaaa-aaaa-aaaa-aaaa-aaaaaaaaaaaa"},"quantity":"x"}]}]}""")]
    [InlineData("""{"vendorBranches":[{"vendorBranchId":"dddddddd-dddd-dddd-dddd-dddddddddddd","items":[{"quantity":2}]}]}""")]
    [InlineData("""{"items":"bad"}""")]
    public void ParseCartSnapshot_rejects_incomplete_or_malformed_payloads(string payload)
    {
        Result<IReadOnlyList<AssistantCartPurchase.CartLineQuantity>> parsed =
            AssistantCartPurchase.ParseCartSnapshot(payload);

        Assert.True(parsed.IsFailure);
    }

    [Fact]
    public void ParseCartSnapshot_branch_with_empty_items_is_valid_empty()
    {
        Result<IReadOnlyList<AssistantCartPurchase.CartLineQuantity>> parsed =
            AssistantCartPurchase.ParseCartSnapshot(
                $$"""{"vendorBranches":[{"vendorBranchId":"{{BranchId}}","items":[]}]}""");

        Assert.True(parsed.IsSuccess);
        Assert.Empty(parsed.Value);
    }

    [Fact]
    public void ReadExistingCartQuantity_does_not_attribute_other_vendor_product_same_catalog_id()
    {
        var otherVendorProduct = Guid.Parse("f3333333-3333-3333-3333-333333333333");
        Result<IReadOnlyList<AssistantCartPurchase.CartLineQuantity>> parsed =
            AssistantCartPurchase.ParseCartSnapshot(
                $$"""
                {
                  "vendorBranches":[
                    {
                      "vendorBranchId":"{{BranchId}}",
                      "items":[
                        {
                          "quantity":8,
                          "vendorProductId":"{{otherVendorProduct}}",
                          "product":{"id":"{{OilId}}","name":"روغن دیگر"}
                        }
                      ]
                    }
                  ]
                }
                """);

        Assert.True(parsed.IsSuccess);
        Assert.Equal(0, AssistantCartPurchase.ReadExistingCartQuantity(
            parsed.Value,
            new AssistantCartPurchase.PreparedLine(
                OilId,
                "روغن",
                AssistantQuantityUnit.Piece,
                1m,
                12,
                BranchId,
                OilVendorProductId,
                null)));
    }

    [Fact]
    public async Task Incomplete_cart_body_is_cart_read_failed_not_orderable()
    {
        var ordering = new FakeOrdering("{}");
        var http = new FakeHttp(new Dictionary<Guid, decimal> { [OilId] = 100m });
        AssistantToolScope scope = Scope([OilId]);

        using var checkArgs = JsonDocument.Parse(
            $$"""{"product_ids":["{{OilId}}"],"quantity":1,"unit":"carton"}""");
        Result<string> checkedAvailability = await AssistantCartPurchase.CheckAvailabilityAsync(
            new FakeCatalog(),
            new FakePricing(),
            ordering,
            http,
            checkArgs.RootElement,
            scope,
            TestContext.Current.CancellationToken);

        Assert.True(checkedAvailability.IsSuccess);
        Assert.Contains("cart_read_failed", checkedAvailability.Value, StringComparison.Ordinal);
        Assert.Contains("\"orderable\":false", checkedAvailability.Value, StringComparison.Ordinal);
        Assert.DoesNotContain("\"orderable\":true", checkedAvailability.Value, StringComparison.Ordinal);
        Assert.DoesNotContain("\"existingCartQuantity\":0", checkedAvailability.Value, StringComparison.Ordinal);
        Assert.Equal(0, http.AvailabilityPosts);
    }

    [Fact]
    public async Task Incomplete_branch_without_items_is_cart_read_failed_not_orderable()
    {
        var ordering = new FakeOrdering("""{"vendorBranches":[{}]}""");
        var http = new FakeHttp(new Dictionary<Guid, decimal> { [OilId] = 100m });
        AssistantToolScope scope = Scope([OilId]);

        using var checkArgs = JsonDocument.Parse(
            $$"""{"product_ids":["{{OilId}}"],"quantity":1,"unit":"carton"}""");
        Result<string> checkedAvailability = await AssistantCartPurchase.CheckAvailabilityAsync(
            new FakeCatalog(),
            new FakePricing(),
            ordering,
            http,
            checkArgs.RootElement,
            scope,
            TestContext.Current.CancellationToken);

        Assert.True(checkedAvailability.IsSuccess);
        Assert.Contains("cart_read_failed", checkedAvailability.Value, StringComparison.Ordinal);
        Assert.Contains("\"orderable\":false", checkedAvailability.Value, StringComparison.Ordinal);
        Assert.DoesNotContain("\"orderable\":true", checkedAvailability.Value, StringComparison.Ordinal);
        Assert.DoesNotContain("\"existingCartQuantity\":0", checkedAvailability.Value, StringComparison.Ordinal);
        Assert.Equal(0, http.AvailabilityPosts);
    }

    [Fact]
    public async Task Incomplete_branch_blocks_only_available_add_without_ordering_call()
    {
        var ordering = new FakeOrdering("""{"vendorBranches":[{}]}""");
        var http = new FakeHttp(new Dictionary<Guid, decimal> { [OilId] = 100m });
        AssistantToolScope scope = Scope([OilId]);

        Result<string> added = await AssistantCartPurchase.AddPreparedAsync(
            new FakeCatalog(),
            new FakePricing(),
            ordering,
            http,
            [(OilId, 1m, AssistantQuantityUnit.Carton)],
            scope,
            "idem-incomplete-branch",
            onlyAvailable: true,
            TestContext.Current.CancellationToken);

        Assert.True(added.IsSuccess);
        Assert.Null(ordering.LastLines);
        Assert.Equal(0, ordering.AddCalls);
        Assert.Contains("cart_read_failed", added.Value, StringComparison.Ordinal);
        Assert.Contains("\"success\":false", added.Value, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Valid_empty_cart_continues_availability_with_zero_existing()
    {
        var ordering = new FakeOrdering(
            $$"""{"id":"33333333-3333-3333-3333-333333333333","customerId":"{{CustomerId}}","vendorBranches":[]}""");
        var http = new FakeHttp(new Dictionary<Guid, decimal> { [OilId] = 100m });
        AssistantToolScope scope = Scope([OilId]);

        using var checkArgs = JsonDocument.Parse(
            $$"""{"product_ids":["{{OilId}}"],"quantity":1,"unit":"carton"}""");
        Result<string> checkedAvailability = await AssistantCartPurchase.CheckAvailabilityAsync(
            new FakeCatalog(),
            new FakePricing(),
            ordering,
            http,
            checkArgs.RootElement,
            scope,
            TestContext.Current.CancellationToken);

        Assert.True(checkedAvailability.IsSuccess);
        Assert.Contains("\"existingCartQuantity\":0", checkedAvailability.Value, StringComparison.Ordinal);
        Assert.Contains("\"orderable\":true", checkedAvailability.Value, StringComparison.Ordinal);
        Assert.Equal(1, http.AvailabilityPosts);
    }

    [Fact]
    public async Task Incomplete_cart_blocks_only_available_add_without_ordering_call()
    {
        var ordering = new FakeOrdering(
            $$$"""{"vendorBranches":[{"vendorBranchId":"{{{BranchId}}}","items":[{"product":{"id":"{{{OilId}}}"}}]}]}""");
        var http = new FakeHttp(new Dictionary<Guid, decimal> { [OilId] = 100m });
        AssistantToolScope scope = Scope([OilId]);

        Result<string> added = await AssistantCartPurchase.AddPreparedAsync(
            new FakeCatalog(),
            new FakePricing(),
            ordering,
            http,
            [(OilId, 1m, AssistantQuantityUnit.Carton)],
            scope,
            "idem-bad-cart",
            onlyAvailable: true,
            TestContext.Current.CancellationToken);

        Assert.True(added.IsSuccess);
        Assert.Null(ordering.LastLines);
        Assert.Equal(0, ordering.AddCalls);
        Assert.Contains("cart_read_failed", added.Value, StringComparison.Ordinal);
        Assert.Contains("\"success\":false", added.Value, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Add_rejects_product_not_in_shown_list()
    {
        var unrelated = Guid.Parse("99999999-9999-9999-9999-999999999999");
        Result<string> added = await AssistantCartPurchase.AddPreparedAsync(
            new FakeCatalog(),
            new FakePricing(),
            new FakeOrdering(BranchedCartJson()),
            new FakeHttp(new Dictionary<Guid, decimal>()),
            [(unrelated, 1m, AssistantQuantityUnit.Carton)],
            new AssistantToolScope(
                Guid.NewGuid(), CustomerId, StoreId, Guid.NewGuid(), "token", [OilId], [OilId]),
            "idem-2",
            onlyAvailable: true,
            TestContext.Current.CancellationToken);

        Assert.True(added.IsSuccess);
        Assert.Contains("not_in_shown_list", added.Value, StringComparison.Ordinal);
    }

    private static AssistantToolScope Scope(Guid[] shown) =>
        new(Guid.NewGuid(), CustomerId, StoreId, Guid.NewGuid(), "token", shown, shown);

    private static string BranchedCartJson() =>
        $$"""
        {
          "id":"33333333-3333-3333-3333-333333333333",
          "customerId":"{{CustomerId}}",
          "vendorBranches":[]
        }
        """;

    private sealed class FakeCatalog : ICatalogApi
    {
        private static readonly Dictionary<Guid, (string Name, int PiecesPerCarton)> Packaging = new()
        {
            [OilId] = ("روغن اویلا", 12),
            [PowderId] = ("پودر بینگو", 4),
            [MissingId] = ("پودر اکتیو", 4)
        };

        public Task<IReadOnlyList<Guid>> SearchProductIdsAsync(
            string searchTerm,
            CancellationToken cancellationToken = default) =>
            Task.FromResult<IReadOnlyList<Guid>>([]);

        public Task<IReadOnlyList<CatalogProductLookupItem>> LookupProductsAsync(
            IReadOnlyCollection<Guid> productIds,
            CancellationToken cancellationToken = default) =>
            Task.FromResult<IReadOnlyList<CatalogProductLookupItem>>(
                [
                    .. productIds
                        .Where(Packaging.ContainsKey)
                        .Select(id => new CatalogProductLookupItem(
                            id,
                            Packaging[id].Name,
                            id.ToString("N")[..8],
                            1,
                            999,
                            1,
                            1000m))
                ]);

        public Task<Result<IReadOnlyList<CatalogProductDiscountFacts>>> GetProductDiscountFactsManyAsync(
            IReadOnlyList<Guid> productIds,
            Guid customerId,
            Guid storeId,
            Guid userId,
            CancellationToken cancellationToken = default) =>
            Task.FromResult(Result.Success<IReadOnlyList<CatalogProductDiscountFacts>>(
                [
                    .. productIds
                        .Where(Packaging.ContainsKey)
                        .Select(id => new CatalogProductDiscountFacts(
                            id,
                            Packaging[id].Name,
                            id.ToString("N")[..8],
                            "عدد",
                            1,
                            999,
                            1,
                            Packaging[id].PiecesPerCarton,
                            0m,
                            [],
                            null,
                            null))
                ]));

        public Task<Result<CatalogProductDiscountFacts>> GetProductDiscountFactsAsync(
            Guid productId,
            Guid customerId,
            Guid storeId,
            Guid userId,
            CancellationToken cancellationToken = default)
        {
            if (!Packaging.TryGetValue(productId, out (string Name, int PiecesPerCarton) pack))
            {
                return Task.FromResult(Result.Failure<CatalogProductDiscountFacts>(
                    Error.NotFound("Catalog.Product", productId.ToString("D"))));
            }

            return Task.FromResult(Result.Success(new CatalogProductDiscountFacts(
                productId,
                pack.Name,
                productId.ToString("N")[..8],
                "عدد",
                1,
                999,
                1,
                pack.PiecesPerCarton,
                0m,
                [],
                null,
                null)));
        }

        public Task<ImportCatalogProductsResponse> ImportProductsAsync(
            ImportCatalogProductsRequest request,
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
    }

    private sealed class FakePricing(Func<Guid, Guid>? branchForProduct = null) : IAssistantPricingClient
    {
        public Task<IReadOnlyList<AssistantProductHit>> ApplyOffersAsync(
            string bearer,
            Guid customerId,
            Guid storeId,
            IReadOnlyList<AssistantProductHit> products,
            CancellationToken cancellationToken) =>
            Task.FromResult(products);

        public Task<IReadOnlyList<AssistantResolvedOffer>> ResolveOffersAsync(
            string bearer,
            Guid customerId,
            Guid storeId,
            IReadOnlyList<(Guid ProductId, int Quantity)> lines,
            CancellationToken cancellationToken)
        {
            IReadOnlyList<AssistantResolvedOffer> offers =
            [
                .. lines.Select(line =>
                {
                    Guid branch = branchForProduct?.Invoke(line.ProductId) ?? BranchId;
                    Guid? vendorProduct = line.ProductId switch
                    {
                        _ when line.ProductId == OilId => OilVendorProductId,
                        _ when line.ProductId == PowderId => PowderVendorProductId,
                        _ => Guid.NewGuid()
                    };
                    return line.ProductId == MissingId
                        ? new AssistantResolvedOffer(line.ProductId, line.Quantity, branch, null, null)
                        : new AssistantResolvedOffer(line.ProductId, line.Quantity, branch, vendorProduct, null);
                })
            ];
            return Task.FromResult(offers);
        }
    }

    private sealed class FakeOrdering : IAssistantOrderingClient
    {
        private readonly Result<string> _cart;
        private readonly Result<string>? _addResult;

        public FakeOrdering(string cartJson)
            : this(Result.Success(cartJson))
        {
        }

        public FakeOrdering(Result<string> cart, Result<string>? addResult = null)
        {
            _cart = cart;
            _addResult = addResult;
        }

        public IReadOnlyList<(Guid ProductId, int Quantity)>? LastLines { get; private set; }
        public bool AllowPartial { get; private set; }
        public int GetCartCalls { get; private set; }
        public int AddCalls { get; private set; }
        public string? LastIdempotencyKey { get; private set; }

        public Task<Result<string>> GetCartAsync(
            string bearer, Guid customerId, Guid storeId, CancellationToken cancellationToken)
        {
            GetCartCalls++;
            return Task.FromResult(_cart);
        }

        public Task<Result<string>> AddProductsAsync(
            string bearer,
            Guid customerId,
            Guid storeId,
            IReadOnlyList<(Guid ProductId, int Quantity)> lines,
            string idempotencyKey,
            CancellationToken cancellationToken,
            bool allowPartialStockFailures = false)
        {
            AddCalls++;
            LastLines = lines;
            AllowPartial = allowPartialStockFailures;
            LastIdempotencyKey = idempotencyKey;
            if (_addResult is not null)
            {
                return Task.FromResult(_addResult);
            }

            string json = JsonSerializer.Serialize(new
            {
                success = true,
                added = lines.Select(line => new { productId = line.ProductId, quantity = line.Quantity }),
                skipped = Array.Empty<object>()
            });
            return Task.FromResult(Result.Success(json));
        }

        public Task<Result<string>> RemoveFromCartAsync(
            string bearer, Guid customerId, Guid storeId, Guid productId, CancellationToken cancellationToken) =>
            Task.FromResult(Result.Success("{}"));

        public Task<Result<string>> GetRecentOrdersAsync(
            string bearer, Guid customerId, Guid storeId, int limit, CancellationToken cancellationToken) =>
            Task.FromResult(Result.Success("[]"));
    }

    private sealed class FakeHttp(
        IReadOnlyDictionary<Guid, decimal>? available = null,
        Guid? failBranch = null) : IAssistantHttpGateway
    {
        public int AvailabilityPosts { get; private set; }
        public int AvailabilityGets { get; private set; }
        public List<Guid> PostedBranchIds { get; } = [];

        public Task<Result<string>> SendAsync(
            string clientName,
            string method,
            string path,
            string bearer,
            string? jsonBody,
            CancellationToken cancellationToken)
        {
            if (method.Equals("GET", StringComparison.OrdinalIgnoreCase)
                && path.Contains("/availability", StringComparison.OrdinalIgnoreCase))
            {
                AvailabilityGets++;
            }

            if (!method.Equals("POST", StringComparison.OrdinalIgnoreCase)
                || !path.Contains("products/availability", StringComparison.OrdinalIgnoreCase))
            {
                return Task.FromResult(Result.Failure<string>(AssistantErrors.Invalid));
            }

            AvailabilityPosts++;
            using var document = JsonDocument.Parse(jsonBody ?? "{}");
            Guid branchId = Guid.Empty;
            if (document.RootElement.TryGetProperty("vendorBranchId", out JsonElement branchNode)
                && branchNode.ValueKind == JsonValueKind.String
                && Guid.TryParse(branchNode.GetString(), out Guid parsedBranch))
            {
                branchId = parsedBranch;
                PostedBranchIds.Add(parsedBranch);
            }

            if (failBranch is Guid failed && failed == branchId)
            {
                return Task.FromResult(Result.Failure<string>(Error.Problem("Inventory.Down", "branch unavailable")));
            }

            var productIds = new List<Guid>();
            if (document.RootElement.TryGetProperty("productIds", out JsonElement ids)
                && ids.ValueKind == JsonValueKind.Array)
            {
                foreach (JsonElement id in ids.EnumerateArray())
                {
                    if (id.ValueKind == JsonValueKind.String && Guid.TryParse(id.GetString(), out Guid productId))
                    {
                        productIds.Add(productId);
                    }
                }
            }

            var items = productIds.Select(productId =>
            {
                decimal qty = available is not null && available.TryGetValue(productId, out decimal value)
                    ? value
                    : 0m;
                return new
                {
                    productId,
                    storeId = StoreId,
                    inStock = qty > 0m,
                    available = qty,
                    warehouseCount = 1
                };
            });

            string json = JsonSerializer.Serialize(new
            {
                storeId = StoreId,
                vendorBranchId = branchId,
                items
            });
            return Task.FromResult(Result.Success(json));
        }
    }
}
