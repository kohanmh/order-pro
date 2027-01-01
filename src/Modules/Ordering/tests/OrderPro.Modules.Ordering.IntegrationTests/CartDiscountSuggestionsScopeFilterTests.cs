using OrderPro.Modules.Ordering.Infrastructure;
using OrderPro.Modules.Ordering.Infrastructure.Carts.Queries;
using OrderPro.BuildingBlocks.Infrastructure.Data.Queries;
using System.Data.Common;
using Dapper;
using Microsoft.Data.SqlClient;
using Microsoft.Extensions.Logging.Abstractions;
using OrderPro.BuildingBlocks.Application.Data;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.Catalog.PublicApi;
using OrderPro.Modules.Engagement.PublicApi;
using OrderPro.Modules.Inventory.PublicApi;
using OrderPro.Modules.Ordering.Application.Abstractions.Engagement;
using OrderPro.Modules.Ordering.Application.Carts.Queries.GetCartDiscountSuggestions;
using OrderPro.Modules.Customers.PublicApi;
using OrderPro.Modules.Pricing.PublicApi;

namespace OrderPro.Modules.Ordering.IntegrationTests;

/// <summary>
/// End-to-end regression for the Stage discount-suggestions failure: a single
/// category-denied product used to fail the whole Catalog facts batch and
/// blank every suggestion. New candidates are now scope-filtered in one bulk
/// read before facts/quotes/stock; an existing line that lost permission is
/// reported as a blocked state instead of silently changing the cart math.
/// </summary>
public sealed class CartDiscountSuggestionsScopeFilterTests
{
    private static readonly Guid ActorId = Guid.Parse("10000000-0000-0000-0000-000000000001");
    private static readonly Guid CustomerId = Guid.Parse("10000000-0000-0000-0000-000000000002");
    private static readonly Guid StoreId = Guid.Parse("10000000-0000-0000-0000-000000000003");
    private static readonly Guid VendorId = Guid.Parse("10000000-0000-0000-0000-000000000004");
    private static readonly Guid BranchId = Guid.Parse("10000000-0000-0000-0000-000000000005");
    private static readonly Guid OtherBranchId = Guid.Parse("10000000-0000-0000-0000-000000000006");
    private static readonly Guid ExistingProduct = Guid.Parse("20000000-0000-0000-0000-000000000001");
    private static readonly Guid DeniedProduct = Guid.Parse("20000000-0000-0000-0000-000000000002");
    private static readonly Guid ValidProduct = Guid.Parse("20000000-0000-0000-0000-000000000003");
    private static readonly Guid BlockedProduct = Guid.Parse("20000000-0000-0000-0000-000000000004");

    [Fact]
    public async Task Denied_candidate_never_reaches_facts_or_pricing_and_valid_suggestions_survive()
    {
        await using Harness? harness = await Harness.CreateAsync();
        if (harness is null)
        {
            return;
        }

        Guid cartId = await harness.SeedCartAsync([(ExistingProduct, 1)]);
        var catalog = new FakeCatalog(
            permitted: [ExistingProduct, ValidProduct],
            factsFor: [ExistingProduct, ValidProduct, DeniedProduct]);
        var engagement = new FakeEngagement(
            candidates: [DeniedProduct, ValidProduct],
            combos:
            [
                new DiscountComboCandidate(
                    Guid.Parse("30000000-0000-0000-0000-000000000001"),
                    "Combo with denied product",
                    [new DiscountComboProductRequirement(DeniedProduct, 1),
                     new DiscountComboProductRequirement(ExistingProduct, 2)])
            ]);
        var pricing = new FakePricing();
        var inventory = new FakeInventory();
        GetCartDiscountSuggestionsQueryHandler handler = harness.CreateHandler(catalog, engagement, pricing, inventory);

        Result<CartDiscountSuggestionsPageResponse> result = await handler.Handle(
            new GetCartDiscountSuggestionsQuery(ActorId, cartId, "token"),
            TestContext.Current.CancellationToken);

        Assert.True(result.IsSuccess);
        Assert.Equal(CartDiscountSuggestionsPageResponse.StatusOk, result.Value.Status);
        Assert.NotEmpty(result.Value.Suggestions);
        Assert.All(
            result.Value.Suggestions,
            suggestion => Assert.NotEqual(DeniedProduct, suggestion.ProductId));
        Assert.Contains(result.Value.Suggestions, suggestion => suggestion.ProductId == ValidProduct);

        // Exactly one bulk Engagement read, scoped to the server cart store.
        Assert.Equal(1, engagement.CandidateCalls);
        Assert.Equal(StoreId, engagement.LastStoreId);

        // One bulk permitted-ids call; the denied candidate is gone before
        // orderability, full facts, target quotes, and stock checks.
        Assert.Single(catalog.PermittedCalls);
        Assert.DoesNotContain(DeniedProduct, catalog.FactsRequestIds.SelectMany(ids => ids));
        Assert.DoesNotContain(DeniedProduct, pricing.ResolveProductsRequestIds.SelectMany(ids => ids));
        Assert.DoesNotContain(DeniedProduct, inventory.RequestedProductIds);
        Assert.Contains(ValidProduct, catalog.FactsRequestIds.SelectMany(ids => ids));
    }

    [Fact]
    public async Task Existing_line_without_permission_blocks_with_removable_cart_item_until_deleted()
    {
        await using Harness? harness = await Harness.CreateAsync();
        if (harness is null)
        {
            return;
        }

        (Guid cartId, Guid blockedCartItemId) = await harness.SeedCartWithIdsAsync(
            [(ExistingProduct, 1), (BlockedProduct, 1)]);
        var catalog = new FakeCatalog(
            permitted: [ExistingProduct, ValidProduct],
            factsFor: [ExistingProduct, BlockedProduct, ValidProduct]);
        var engagement = new FakeEngagement(candidates: [ValidProduct], combos: []);
        var pricing = new FakePricing();
        var inventory = new FakeInventory();
        GetCartDiscountSuggestionsQueryHandler handler = harness.CreateHandler(catalog, engagement, pricing, inventory);
        var query = new GetCartDiscountSuggestionsQuery(ActorId, cartId, "token");

        Result<CartDiscountSuggestionsPageResponse> blocked = await handler.Handle(
            query,
            TestContext.Current.CancellationToken);

        Assert.True(blocked.IsSuccess);
        Assert.Equal(CartDiscountSuggestionsPageResponse.StatusPartial, blocked.Value.Status);
        Assert.NotEmpty(blocked.Value.Suggestions);
        CartDiscountSuggestionBlockedItemResponse blockedItem = Assert.Single(blocked.Value.BlockedItems);
        Assert.Equal(blockedCartItemId, blockedItem.CartItemId);
        Assert.Equal(BlockedProduct, blockedItem.ProductId);
        Assert.Equal(CartDiscountSuggestionBlockedReasons.ProductNotAllowed, blockedItem.Reason);
        Assert.DoesNotContain(BlockedProduct, catalog.FactsRequestIds.SelectMany(ids => ids));
        Assert.All(
            blocked.Value.Suggestions,
            suggestion => Assert.NotEqual(BlockedProduct, suggestion.ProductId));

        // The existing delete path does not depend on category permission:
        // once the line is gone, suggestions are computed for the new cart.
        await harness.DeleteCartItemAsync(blockedCartItemId);
        Result<CartDiscountSuggestionsPageResponse> recovered = await handler.Handle(
            query,
            TestContext.Current.CancellationToken);

        Assert.True(recovered.IsSuccess);
        Assert.Equal(CartDiscountSuggestionsPageResponse.StatusOk, recovered.Value.Status);
        Assert.NotEmpty(recovered.Value.Suggestions);
    }

    [Fact]
    public async Task Unrelated_out_of_stock_line_does_not_remove_other_suggestions()
    {
        await using Harness? harness = await Harness.CreateAsync();
        if (harness is null)
        {
            return;
        }

        (Guid cartId, Guid blockedCartItemId) = await harness.SeedCartWithIdsAsync(
            [(ExistingProduct, 1), (BlockedProduct, 1)]);
        var catalog = new FakeCatalog(
            permitted: [ExistingProduct, BlockedProduct, ValidProduct],
            factsFor: [ExistingProduct, BlockedProduct, ValidProduct]);
        var engagement = new FakeEngagement(candidates: [ValidProduct], combos: []);
        var inventory = new FakeInventory { OutOfStockProductId = BlockedProduct };
        GetCartDiscountSuggestionsQueryHandler handler = harness.CreateHandler(
            catalog, engagement, new FakePricing(), inventory);

        Result<CartDiscountSuggestionsPageResponse> result = await handler.Handle(
            new GetCartDiscountSuggestionsQuery(ActorId, cartId, "token", VendorBranchId: BranchId),
            TestContext.Current.CancellationToken);

        Assert.True(result.IsSuccess);
        Assert.Equal(CartDiscountSuggestionsPageResponse.StatusPartial, result.Value.Status);
        Assert.NotEmpty(result.Value.Suggestions);
        CartDiscountSuggestionBlockedItemResponse blockedItem = Assert.Single(result.Value.BlockedItems);
        Assert.Equal(blockedCartItemId, blockedItem.CartItemId);
        Assert.Equal(BlockedProduct, blockedItem.ProductId);
        Assert.Equal(CartDiscountSuggestionBlockedReasons.OutOfStock, blockedItem.Reason);
        Assert.All(
            result.Value.Suggestions,
            suggestion => Assert.NotEqual(BlockedProduct, suggestion.ProductId));
    }

    [Fact]
    public async Task Inventory_lookup_failure_is_not_reported_as_out_of_stock()
    {
        await using Harness? harness = await Harness.CreateAsync();
        if (harness is null)
        {
            return;
        }

        Guid cartId = await harness.SeedCartAsync([(ExistingProduct, 1)]);
        var catalog = new FakeCatalog(
            permitted: [ExistingProduct, ValidProduct],
            factsFor: [ExistingProduct, ValidProduct]);
        var inventory = new FakeInventory { FailProductId = ExistingProduct };
        GetCartDiscountSuggestionsQueryHandler handler = harness.CreateHandler(
            catalog,
            new FakeEngagement(candidates: [ValidProduct], combos: []),
            new FakePricing(),
            inventory);

        Result<CartDiscountSuggestionsPageResponse> result = await handler.Handle(
            new GetCartDiscountSuggestionsQuery(ActorId, cartId, "token", VendorBranchId: BranchId),
            TestContext.Current.CancellationToken);

        Assert.True(result.IsSuccess);
        Assert.Equal(CartDiscountSuggestionsPageResponse.StatusBlocked, result.Value.Status);
        Assert.Empty(result.Value.Suggestions);
        CartDiscountSuggestionBlockedItemResponse blockedItem = Assert.Single(result.Value.BlockedItems);
        Assert.Equal(CartDiscountSuggestionBlockedReasons.InventoryUnavailable, blockedItem.Reason);
        Assert.NotEqual(CartDiscountSuggestionBlockedReasons.OutOfStock, blockedItem.Reason);
    }

    [Fact]
    public async Task Permitted_scope_failure_is_unavailable_not_treated_as_permitted()
    {
        await using Harness? harness = await Harness.CreateAsync();
        if (harness is null)
        {
            return;
        }

        Guid cartId = await harness.SeedCartAsync([(ExistingProduct, 1)]);
        var catalog = new FakeCatalog(
            permitted: [ExistingProduct, ValidProduct],
            factsFor: [ExistingProduct, ValidProduct])
        {
            FailPermitted = true
        };
        var engagement = new FakeEngagement(candidates: [ValidProduct], combos: []);
        GetCartDiscountSuggestionsQueryHandler handler = harness.CreateHandler(
            catalog, engagement, new FakePricing(), new FakeInventory());

        Result<CartDiscountSuggestionsPageResponse> result = await handler.Handle(
            new GetCartDiscountSuggestionsQuery(ActorId, cartId, "token"),
            TestContext.Current.CancellationToken);

        Assert.True(result.IsSuccess);
        Assert.Equal(CartDiscountSuggestionsPageResponse.StatusUnavailable, result.Value.Status);
        Assert.Empty(result.Value.Suggestions);
        Assert.Empty(result.Value.BlockedItems);
        Assert.Empty(result.Value.FailedVendorBranchIds);
        Assert.Empty(catalog.FactsRequestIds);
    }

    [Fact]
    public async Task All_candidates_invalid_returns_genuinely_empty_ok()
    {
        await using Harness? harness = await Harness.CreateAsync();
        if (harness is null)
        {
            return;
        }

        Guid cartId = await harness.SeedCartAsync([(ExistingProduct, 1)]);
        var catalog = new FakeCatalog(
            permitted: [ExistingProduct],
            factsFor: [ExistingProduct, DeniedProduct]);
        var engagement = new FakeEngagement(candidates: [DeniedProduct], combos: []) { SuggestTargets = false };
        GetCartDiscountSuggestionsQueryHandler handler = harness.CreateHandler(
            catalog, engagement, new FakePricing(), new FakeInventory());

        Result<CartDiscountSuggestionsPageResponse> result = await handler.Handle(
            new GetCartDiscountSuggestionsQuery(ActorId, cartId, "token"),
            TestContext.Current.CancellationToken);

        Assert.True(result.IsSuccess);
        Assert.Equal(CartDiscountSuggestionsPageResponse.StatusEmpty, result.Value.Status);
        Assert.Empty(result.Value.Suggestions);
        Assert.Empty(result.Value.BlockedItems);
        Assert.DoesNotContain(DeniedProduct, catalog.FactsRequestIds.SelectMany(ids => ids));
    }

    [Fact]
    public async Task Invalid_branch_is_rejected_before_loading_discount_candidates()
    {
        await using Harness? harness = await Harness.CreateAsync();
        if (harness is null)
        {
            return;
        }

        Guid cartId = await harness.SeedCartAsync([(ExistingProduct, 1)]);
        var engagement = new FakeEngagement(candidates: [ValidProduct], combos: []);
        GetCartDiscountSuggestionsQueryHandler handler = harness.CreateHandler(
            new FakeCatalog([ExistingProduct, ValidProduct], [ExistingProduct, ValidProduct]),
            engagement, new FakePricing(), new FakeInventory());

        Result<CartDiscountSuggestionsPageResponse> result = await handler.Handle(
            new GetCartDiscountSuggestionsQuery(ActorId, cartId, "token", VendorBranchId: OtherBranchId),
            TestContext.Current.CancellationToken);

        Assert.True(result.IsFailure);
        Assert.Equal(0, engagement.CandidateCalls);
    }

    [Fact]
    public async Task Branch_request_passes_store_and_branch_to_candidates_and_keeps_scope()
    {
        await using Harness? harness = await Harness.CreateAsync();
        if (harness is null)
        {
            return;
        }

        Guid cartId = await harness.SeedCartAsync([(ExistingProduct, 1)]);
        var engagement = new FakeEngagement(candidates: [ValidProduct], combos: []);
        GetCartDiscountSuggestionsQueryHandler handler = harness.CreateHandler(
            new FakeCatalog([ExistingProduct, ValidProduct], [ExistingProduct, ValidProduct]),
            engagement, new FakePricing(), new FakeInventory());

        Result<CartDiscountSuggestionsPageResponse> result = await handler.Handle(
            new GetCartDiscountSuggestionsQuery(ActorId, cartId, "token", VendorBranchId: BranchId),
            TestContext.Current.CancellationToken);

        Assert.True(result.IsSuccess);
        Assert.Equal(StoreId, engagement.LastStoreId);
        Assert.Equal(BranchId, engagement.LastBranchId);
        Assert.All(result.Value.Suggestions, item => Assert.Equal(BranchId, item.VendorBranchId));
    }

    [Fact]
    public async Task Conditional_combo_suggests_only_orderable_optional_products_that_unlock_the_quote()
    {
        await using Harness? harness = await Harness.CreateAsync();
        if (harness is null)
        {
            return;
        }

        var discountId = Guid.NewGuid();
        Guid cartId = await harness.SeedCartAsync([(ExistingProduct, 2)]);
        var catalog = new FakeCatalog(
            [ExistingProduct, ValidProduct, DeniedProduct, BlockedProduct],
            [ExistingProduct, ValidProduct, DeniedProduct, BlockedProduct]);
        var engagement = new FakeEngagement(
            [ValidProduct, DeniedProduct, BlockedProduct],
            [
                new DiscountComboCandidate(discountId, "Conditional combo",
                    [
                        new DiscountComboProductRequirement(ExistingProduct, 2, IsExact: false),
                        new DiscountComboProductRequirement(ValidProduct, 1, IsRequired: false),
                        new DiscountComboProductRequirement(DeniedProduct, 1, IsRequired: false),
                        new DiscountComboProductRequirement(BlockedProduct, 1, IsRequired: false)
                    ],
                    MinimumDistinctProducts: 2,
                    MaximumDistinctProducts: 2)
            ])
        {
            SuggestTargets = false,
            QuoteOverride = lines =>
            {
                long subtotal = lines.Sum(line => line.UnitPriceMinorUnits * line.Quantity);
                EngagementCartPriceLine? qualifying = lines.FirstOrDefault(line =>
                    (line.ProductId == ValidProduct || line.ProductId == BlockedProduct) && line.Quantity == 1);
                return qualifying is null
                    ? new EngagementCartQuote(subtotal, 0, subtotal, [])
                    : new EngagementCartQuote(subtotal, 40_000, subtotal - 40_000,
                        [new EngagementAppliedCartDiscount(discountId, "Conditional combo", string.Empty, 40_000, 0,
                            [new EngagementCartDiscountAllocation(qualifying.ItemId, 40_000)])]);
            }
        };
        var pricing = new FakePricing { OtherBranchProductId = DeniedProduct };
        var inventory = new FakeInventory { OutOfStockProductId = BlockedProduct };
        GetCartDiscountSuggestionsQueryHandler handler = harness.CreateHandler(catalog, engagement, pricing, inventory);

        Result<CartDiscountSuggestionsPageResponse> result = await handler.Handle(
            new GetCartDiscountSuggestionsQuery(ActorId, cartId, "token", VendorBranchId: BranchId),
            TestContext.Current.CancellationToken);

        Assert.True(result.IsSuccess);
        Assert.Equal(ValidProduct, Assert.Single(result.Value.Suggestions).ProductId);
        Assert.DoesNotContain(DeniedProduct, inventory.RequestedProductIds);
        Assert.Contains(BlockedProduct, inventory.RequestedProductIds);
    }

    [Fact]
    public async Task Branch_request_reads_only_cart_items_from_requested_branch()
    {
        await using Harness? harness = await Harness.CreateAsync();
        if (harness is null)
        {
            return;
        }

        Guid cartId = await harness.SeedCartAsync([(ExistingProduct, 1)]);
        await harness.AddCartItemAsync(cartId, BlockedProduct, 1, OtherBranchId);
        var catalog = new FakeCatalog(
            permitted: [ExistingProduct, BlockedProduct, ValidProduct],
            factsFor: [ExistingProduct, BlockedProduct, ValidProduct]);
        GetCartDiscountSuggestionsQueryHandler handler = harness.CreateHandler(
            catalog,
            new FakeEngagement(candidates: [ValidProduct], combos: []),
            new FakePricing(),
            new FakeInventory());

        Result<CartDiscountSuggestionsPageResponse> result = await handler.Handle(
            new GetCartDiscountSuggestionsQuery(ActorId, cartId, "token", VendorBranchId: BranchId),
            TestContext.Current.CancellationToken);

        Assert.True(result.IsSuccess);
        Assert.DoesNotContain(BlockedProduct, catalog.PermittedCalls.SelectMany(ids => ids));
        Assert.DoesNotContain(BlockedProduct, catalog.FactsRequestIds.SelectMany(ids => ids));
    }

    [Fact]
    public async Task Candidate_pricing_failure_is_unavailable_not_an_empty_success()
    {
        await using Harness? harness = await Harness.CreateAsync();
        if (harness is null)
        {
            return;
        }

        Guid cartId = await harness.SeedCartAsync([(ExistingProduct, 1)]);
        var pricing = new FakePricing { FailProductOffers = true };
        GetCartDiscountSuggestionsQueryHandler handler = harness.CreateHandler(
            new FakeCatalog([ExistingProduct, ValidProduct], [ExistingProduct, ValidProduct]),
            new FakeEngagement(candidates: [ValidProduct], combos: []),
            pricing, new FakeInventory());

        Result<CartDiscountSuggestionsPageResponse> result = await handler.Handle(
            new GetCartDiscountSuggestionsQuery(ActorId, cartId, "token", VendorBranchId: BranchId),
            TestContext.Current.CancellationToken);

        Assert.True(result.IsSuccess);
        Assert.Equal(CartDiscountSuggestionsPageResponse.StatusUnavailable, result.Value.Status);
        Assert.Empty(result.Value.Suggestions);
        Assert.Empty(result.Value.FailedVendorBranchIds);
    }

    [Fact]
    public async Task Unavailable_sibling_branch_keeps_suggestions_from_the_healthy_branch()
    {
        await using Harness? harness = await Harness.CreateAsync();
        if (harness is null)
        {
            return;
        }

        Guid cartId = await harness.SeedCartAsync([(ExistingProduct, 1)]);
        await harness.AddCartItemAsync(cartId, BlockedProduct, 1, OtherBranchId);
        var engagement = new FakeEngagement(candidates: [ValidProduct], combos: [])
        {
            FailCandidatesForBranchId = OtherBranchId
        };
        var customers = new FakeCustomerApi { AssignedBranchIds = [BranchId, OtherBranchId] };
        GetCartDiscountSuggestionsQueryHandler handler = harness.CreateHandler(
            new FakeCatalog([ExistingProduct, ValidProduct, BlockedProduct], [ExistingProduct, ValidProduct, BlockedProduct]),
            engagement,
            new FakePricing(),
            new FakeInventory(),
            customers);

        Result<CartDiscountSuggestionsPageResponse> result = await handler.Handle(
            new GetCartDiscountSuggestionsQuery(ActorId, cartId, "token", VendorBranchId: null),
            TestContext.Current.CancellationToken);

        Assert.True(result.IsSuccess);
        Assert.Equal(1, engagement.FailedBranchCalls);
        Assert.Equal(CartDiscountSuggestionsPageResponse.StatusOk, result.Value.Status);
        Assert.NotEmpty(result.Value.Suggestions);
        Assert.Contains(result.Value.Suggestions, suggestion => suggestion.ProductId == ValidProduct);
        Assert.All(result.Value.Suggestions, suggestion => Assert.Equal(BranchId, suggestion.VendorBranchId));
        Assert.DoesNotContain(result.Value.Suggestions, suggestion => suggestion.VendorBranchId == OtherBranchId);
        Assert.Equal(OtherBranchId, Assert.Single(result.Value.FailedVendorBranchIds));
    }

    [Fact]
    public async Task Sibling_branch_throw_keeps_suggestions_from_the_healthy_branch()
    {
        await using Harness? harness = await Harness.CreateAsync();
        if (harness is null)
        {
            return;
        }

        Guid cartId = await harness.SeedCartAsync([(ExistingProduct, 1)]);
        await harness.AddCartItemAsync(cartId, BlockedProduct, 1, OtherBranchId);
        var engagement = new FakeEngagement(candidates: [ValidProduct], combos: [])
        {
            ThrowingBranchId = OtherBranchId
        };
        var customers = new FakeCustomerApi { AssignedBranchIds = [BranchId, OtherBranchId] };
        GetCartDiscountSuggestionsQueryHandler handler = harness.CreateHandler(
            new FakeCatalog([ExistingProduct, ValidProduct, BlockedProduct], [ExistingProduct, ValidProduct, BlockedProduct]),
            engagement,
            new FakePricing(),
            new FakeInventory(),
            customers);

        Result<CartDiscountSuggestionsPageResponse> result = await handler.Handle(
            new GetCartDiscountSuggestionsQuery(ActorId, cartId, "token"),
            TestContext.Current.CancellationToken);

        Assert.True(result.IsSuccess);
        Assert.Equal(CartDiscountSuggestionsPageResponse.StatusOk, result.Value.Status);
        Assert.Contains(result.Value.Suggestions, suggestion => suggestion.ProductId == ValidProduct);
        Assert.All(result.Value.Suggestions, suggestion => Assert.Equal(BranchId, suggestion.VendorBranchId));
        Assert.Equal(OtherBranchId, Assert.Single(result.Value.FailedVendorBranchIds));
    }

    [Fact]
    public async Task Requested_branch_stays_unavailable_when_cart_has_a_healthy_sibling()
    {
        await using Harness? harness = await Harness.CreateAsync();
        if (harness is null)
        {
            return;
        }

        Guid cartId = await harness.SeedCartAsync([(ExistingProduct, 1)]);
        await harness.AddCartItemAsync(cartId, BlockedProduct, 1, OtherBranchId);
        var engagement = new FakeEngagement(candidates: [ValidProduct], combos: [])
        {
            FailCandidatesForBranchId = OtherBranchId
        };
        var customers = new FakeCustomerApi { AssignedBranchIds = [BranchId, OtherBranchId] };
        GetCartDiscountSuggestionsQueryHandler handler = harness.CreateHandler(
            new FakeCatalog([ExistingProduct, ValidProduct, BlockedProduct], [ExistingProduct, ValidProduct, BlockedProduct]),
            engagement,
            new FakePricing(),
            new FakeInventory(),
            customers);

        Result<CartDiscountSuggestionsPageResponse> result = await handler.Handle(
            new GetCartDiscountSuggestionsQuery(ActorId, cartId, "token", VendorBranchId: OtherBranchId),
            TestContext.Current.CancellationToken);

        Assert.True(result.IsSuccess);
        Assert.Equal(CartDiscountSuggestionsPageResponse.StatusUnavailable, result.Value.Status);
        Assert.Empty(result.Value.Suggestions);
        Assert.Empty(result.Value.BlockedItems);
        Assert.Empty(result.Value.FailedVendorBranchIds);
        Assert.Equal(0, engagement.CandidateCalls);
        Assert.Equal(1, engagement.FailedBranchCalls);
    }

    private sealed class Harness : IAsyncDisposable
    {
        private readonly string _connectionString;
        private readonly string _databaseName;
        private readonly SqlConnection _master;

        private Harness(string connectionString, string databaseName, SqlConnection master)
        {
            _connectionString = connectionString;
            _databaseName = databaseName;
            _master = master;
        }

        public static async Task<Harness?> CreateAsync()
        {
            string? configured = Environment.GetEnvironmentVariable("ORDERPRO_ORDERING_TEST_SQLSERVER");
            if (string.IsNullOrWhiteSpace(configured))
            {
                Assert.Skip("ORDERPRO_ORDERING_TEST_SQLSERVER is not set. This check needs a local SQL Server.");
                return null;
            }

            CancellationToken cancellationToken = TestContext.Current.CancellationToken;
            var masterBuilder = new SqlConnectionStringBuilder(configured) { InitialCatalog = "master" };
            string databaseName = $"OrderPro_Suggestions_{Guid.NewGuid():N}";
            var testBuilder = new SqlConnectionStringBuilder(masterBuilder.ConnectionString)
            {
                InitialCatalog = databaseName
            };
            var master = new SqlConnection(masterBuilder.ConnectionString);
            await master.OpenAsync(cancellationToken);
            await master.ExecuteAsync($"CREATE DATABASE [{databaseName}]");
            await using (var setup = new SqlConnection(testBuilder.ConnectionString))
            {
                await setup.OpenAsync(cancellationToken);
                await setup.ExecuteAsync("CREATE SCHEMA [ordering]");
                await setup.ExecuteAsync(
                    """
                    CREATE TABLE [ordering].Carts (
                        Id uniqueidentifier NOT NULL PRIMARY KEY,
                        UserId uniqueidentifier NOT NULL,
                        CustomerId uniqueidentifier NOT NULL,
                        StoreId uniqueidentifier NOT NULL,
                        CouponCodes nvarchar(500) NULL,
                        RowVersion rowversion NOT NULL);
                    CREATE TABLE [ordering].CartItems (
                        Id uniqueidentifier NOT NULL PRIMARY KEY,
                        CartId uniqueidentifier NOT NULL,
                        ProductId uniqueidentifier NOT NULL,
                        VendorProductId uniqueidentifier NOT NULL,
                        VendorBranchId uniqueidentifier NULL,
                        Quantity int NOT NULL);
                    """);
            }

            return new Harness(testBuilder.ConnectionString, databaseName, master);
        }

        public async Task<Guid> SeedCartAsync(IReadOnlyList<(Guid ProductId, int Quantity)> items)
        {
            (Guid cartId, _) = await SeedCartWithIdsAsync(items);
            return cartId;
        }

        public async Task<(Guid CartId, Guid FirstItemId)> SeedCartWithIdsAsync(
            IReadOnlyList<(Guid ProductId, int Quantity)> items)
        {
            var cartId = Guid.NewGuid();
            Guid[] itemIds = items.Select(_ => Guid.NewGuid()).ToArray();
            await using var connection = new SqlConnection(_connectionString);
            await connection.OpenAsync(TestContext.Current.CancellationToken);
            await connection.ExecuteAsync(
                """
                INSERT INTO [ordering].Carts (Id, UserId, CustomerId, StoreId, CouponCodes)
                VALUES (@CartId, @UserId, @CustomerId, @StoreId, N'');
                """,
                new { CartId = cartId, UserId = ActorId, CustomerId, StoreId });
            for (int index = 0; index < items.Count; index++)
            {
                await connection.ExecuteAsync(
                    """
                    INSERT INTO [ordering].CartItems (Id, CartId, ProductId, VendorProductId, VendorBranchId, Quantity)
                    VALUES (@Id, @CartId, @ProductId, @VendorProductId, @VendorBranchId, @Quantity);
                    """,
                    new
                    {
                        Id = itemIds[index],
                        CartId = cartId,
                        items[index].ProductId,
                        VendorProductId = VendorProductId(items[index].ProductId),
                        VendorBranchId = BranchId,
                        items[index].Quantity
                    });
            }

            return (cartId, itemIds[^1]);
        }

        public async Task DeleteCartItemAsync(Guid cartItemId)
        {
            await using var connection = new SqlConnection(_connectionString);
            await connection.OpenAsync(TestContext.Current.CancellationToken);
            await connection.ExecuteAsync(
                "DELETE FROM [ordering].CartItems WHERE Id = @Id",
                new { Id = cartItemId });
        }

        public async Task AddCartItemAsync(Guid cartId, Guid productId, int quantity, Guid vendorBranchId)
        {
            await using var connection = new SqlConnection(_connectionString);
            await connection.OpenAsync(TestContext.Current.CancellationToken);
            await connection.ExecuteAsync(
                """
                INSERT INTO [ordering].CartItems (Id, CartId, ProductId, VendorProductId, VendorBranchId, Quantity)
                VALUES (@Id, @CartId, @ProductId, @VendorProductId, @VendorBranchId, @Quantity);
                """,
                new
                {
                    Id = Guid.NewGuid(),
                    CartId = cartId,
                    ProductId = productId,
                    VendorProductId = VendorProductId(productId),
                    VendorBranchId = vendorBranchId,
                    Quantity = quantity
                });
        }

        public GetCartDiscountSuggestionsQueryHandler CreateHandler(
            FakeCatalog catalog,
            FakeEngagement engagement,
            FakePricing pricing,
            FakeInventory inventory,
            FakeCustomerApi? customers = null)
        {
            customers ??= new FakeCustomerApi();
            return new(
                new CartQueryRepository(new DapperQueryExecutor<OrderingQueryModule>(new SqlFactory(_connectionString),
                    new ModuleQueryOptions<OrderingQueryModule>("ordering", "ordering", 30, 500) { EnforceSchemaOwnership = true },
                    NullLogger<DapperQueryExecutor<OrderingQueryModule>>.Instance, null)),
                catalog,
                customers,
                customers,
                pricing,
                engagement,
                inventory,
                NullLogger<GetCartDiscountSuggestionsQueryHandler>.Instance);
        }

        public async ValueTask DisposeAsync()
        {
            await _master.ExecuteAsync(
                $"ALTER DATABASE [{_databaseName}] SET SINGLE_USER WITH ROLLBACK IMMEDIATE; DROP DATABASE [{_databaseName}]");
            await _master.DisposeAsync();
        }

        internal static Guid VendorProductId(Guid productId) =>
            Guid.Parse($"50000000-0000-0000-0000-{productId.ToString("N")[20..]}");
    }

    private sealed class SqlFactory(string connectionString) : IDbConnectionFactory
    {
        public async ValueTask<DbConnection> OpenConnectionAsync(CancellationToken cancellationToken = default)
        {
            var connection = new SqlConnection(connectionString);
            await connection.OpenAsync(cancellationToken);
            return connection;
        }
    }

    private sealed class FakeCustomerApi : ICustomerStoreAccessApi, ICustomerDirectoryApi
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

        Task<Result> ICustomerDirectoryApi.EnsureRegisteredCustomerAsync(
            Guid userId,
            string firstName,
            string lastName,
            string mobile,
            string nationalCode,
            CancellationToken cancellationToken) =>
            Task.FromResult(Result.Failure(
                Error.Problem("Customers.RegistrationUnavailable", "Customer registration is not available.")));

        Task<IReadOnlyList<Guid>> ICustomerDirectoryApi.GetAssignedVendorIdsForStoreAsync(
            Guid storeId,
            CancellationToken cancellationToken) =>
            Task.FromResult<IReadOnlyList<Guid>>([]);

        Task<IReadOnlyDictionary<Guid, string>> ICustomerDirectoryApi.GetStoreNamesAsync(
            IReadOnlyList<Guid> storeIds,
            CancellationToken cancellationToken) =>
            Task.FromResult<IReadOnlyDictionary<Guid, string>>(new Dictionary<Guid, string>());

        Task<IReadOnlyList<Guid>> ICustomerDirectoryApi.FindNearbyActiveStoreIdsAsync(
            Guid originStoreId,
            double radiusKilometers,
            int maxCandidates,
            CancellationToken cancellationToken) =>
            Task.FromResult<IReadOnlyList<Guid>>([]);

        Task<Result<IReadOnlyDictionary<Guid, string>>> ICustomerDirectoryApi.LookupCustomerNamesAsync(
            IReadOnlyList<Guid> customerIds, CancellationToken cancellationToken) =>
            throw new NotSupportedException();

        Task<Result<IReadOnlyDictionary<Guid, string>>> ICustomerDirectoryApi.LookupStoreNamesAsync(
            IReadOnlyList<Guid> storeIds, CancellationToken cancellationToken) =>
            throw new NotSupportedException();

        Task<Result<IReadOnlyList<Guid>>> ICustomerDirectoryApi.LookupStoreVendorBranchIdsAsync(
            Guid storeId, CancellationToken cancellationToken) =>
            throw new NotSupportedException();

        public Guid[] AssignedBranchIds { get; init; } = [BranchId];

        public Task<IReadOnlyList<Guid>> GetStoreVendorBranchIdsAsync(
            Guid storeId, CancellationToken cancellationToken = default) =>
            Task.FromResult<IReadOnlyList<Guid>>(storeId == StoreId ? AssignedBranchIds : []);

        public Task<Result<IReadOnlyList<CustomerStoreVendorBranch>>> GetStoreVendorBranchesAsync(
            Guid storeId, CancellationToken cancellationToken = default) =>
            Task.FromResult(Result.Success<IReadOnlyList<CustomerStoreVendorBranch>>(
                storeId == StoreId
                    ? [.. AssignedBranchIds.Select(branchId => new CustomerStoreVendorBranch(branchId, VendorId))]
                    : []));

        public Task<CustomerDiscountAudienceLookup> GetDiscountAudienceAsync(
            Guid userId,
            Guid customerId,
            Guid? storeId,
            bool delegated = false,
            CancellationToken cancellationToken = default) =>
            Task.FromResult(new CustomerDiscountAudienceLookup(
                true,
                new CustomerDiscountAudience(
                    customerId,
                    storeId,
                    [],
                    [],
                    null,
                    null,
                    string.Empty,
                    string.Empty,
                    string.Empty,
                    string.Empty,
                    string.Empty,
                    string.Empty,
                    string.Empty,
                    string.Empty,
                    string.Empty,
                    string.Empty)));

        public Task<bool> IsVendorAssignedToStoreAsync(
            Guid storeId, Guid vendorId, CancellationToken cancellationToken = default) =>
            throw new NotSupportedException();

        public Task<bool> IsStoreAccessibleAsync(
            Guid userId, Guid customerId, Guid storeId, CancellationToken cancellationToken = default) =>
            throw new NotSupportedException();

        public Task<CustomerStorefrontAudienceLookup> GetStorefrontAudienceAsync(
            Guid userId, Guid customerId, Guid storeId, CancellationToken cancellationToken = default) =>
            throw new NotSupportedException();

        public Task<IReadOnlyList<Guid>> GetAssignedCustomerCategoryIdsAsync(
            Guid customerId, CancellationToken cancellationToken = default) =>
            throw new NotSupportedException();

        public Task<IReadOnlyList<Guid>> GetAssignedStoreCategoryIdsAsync(
            Guid storeId, CancellationToken cancellationToken = default) =>
            throw new NotSupportedException();

        public Task<IReadOnlyDictionary<Guid, string>> GetCustomerNamesAsync(
            IReadOnlyList<Guid> customerIds, CancellationToken cancellationToken = default) =>
            throw new NotSupportedException();

        public Task<IReadOnlyDictionary<Guid, string>> GetCustomerCategoryNamesAsync(
            IReadOnlyList<Guid> customerCategoryIds, CancellationToken cancellationToken = default) =>
            throw new NotSupportedException();

        public Task<IReadOnlyDictionary<Guid, string>> GetStoreCategoryNamesAsync(
            IReadOnlyList<Guid> storeCategoryIds, CancellationToken cancellationToken = default) =>
            throw new NotSupportedException();
    }

    private sealed class FakeCatalog(
        IReadOnlyCollection<Guid> permitted,
        IReadOnlyCollection<Guid> factsFor) : ICatalogQueryApi, ICatalogImportApi
    {
        private readonly HashSet<Guid> _permitted = [.. permitted];
        private readonly HashSet<Guid> _factsFor = [.. factsFor];

        public bool FailPermitted { get; set; }
        public List<Guid[]> PermittedCalls { get; } = [];
        public List<Guid[]> FactsRequestIds { get; } = [];

        public Task<Result<IReadOnlyList<Guid>>> GetPermittedProductIdsAsync(
            IReadOnlyList<Guid> productIds,
            Guid userId,
            CancellationToken cancellationToken = default)
        {
            PermittedCalls.Add([.. productIds]);
            return FailPermitted
                ? Task.FromResult(Result.Failure<IReadOnlyList<Guid>>(
                    Error.Problem("Catalog.Unavailable", "Catalog unavailable.")))
                : Task.FromResult(Result.Success<IReadOnlyList<Guid>>(
                    [.. productIds.Where(_permitted.Contains)]));
        }

        public Task<Result<IReadOnlyList<CatalogProductDiscountFacts>>> GetProductDiscountFactsManyAsync(
            IReadOnlyList<Guid> productIds,
            Guid customerId,
            Guid storeId,
            Guid userId,
            CancellationToken cancellationToken = default)
        {
            FactsRequestIds.Add([.. productIds]);
            Guid[] ids = [.. productIds.Where(id => id != Guid.Empty).Distinct()];
            if (ids.Length is 0 or > 100)
            {
                return Task.FromResult(Result.Failure<IReadOnlyList<CatalogProductDiscountFacts>>(
                    Error.Problem("Products.InvalidProductIds", "لیست شناسه محصولات نامعتبر است.")));
            }

            IReadOnlyList<CatalogProductDiscountFacts> facts =
            [
                .. ids
                    .Where(_factsFor.Contains)
                    .Select(id => new CatalogProductDiscountFacts(
                        id,
                        $"Product {id:N}",
                        $"SKU-{id:N}",
                        "piece",
                        1,
                        1000,
                        1,
                        1,
                        0m,
                        [],
                        null,
                        null))
            ];
            return Task.FromResult(Result.Success(facts));
        }

        public Task<Result<CatalogProductDiscountFacts>> GetProductDiscountFactsAsync(
            Guid productId,
            Guid customerId,
            Guid storeId,
            Guid userId,
            CancellationToken cancellationToken = default) =>
            Task.FromResult(Result.Success(new CatalogProductDiscountFacts(
                productId, "Product", "SKU", "piece", 1, 1000, 1, 1, 0m, [], null, null)));





        public Task<IReadOnlyList<OrderPro.Modules.Catalog.PublicApi.CatalogProductLookupItem>> LookupProductsAsync(
            IReadOnlyCollection<Guid> productIds,
            CancellationToken cancellationToken = default) =>
            throw new NotSupportedException();

        public Task<IReadOnlyList<CatalogProductDisplayLookup>> LookupProductDisplaysAsync(
            IReadOnlyCollection<Guid> productIds,
            CancellationToken cancellationToken = default) =>
            Task.FromResult<IReadOnlyList<CatalogProductDisplayLookup>>(
            [
                .. productIds.Select(id => new CatalogProductDisplayLookup(
                    id,
                    $"Product {id:N}",
                    $"SKU-{id:N}",
                    "piece",
                    "piece"))
            ]);
    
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

    private sealed class FakeEngagement(
        IReadOnlyList<Guid> candidates,
        IReadOnlyList<DiscountComboCandidate> combos) : IEngagementPricingApi, IEngagementReservationApi
    {
        public bool SuggestTargets { get; set; } = true;
        public Func<IReadOnlyList<EngagementCartPriceLine>, EngagementCartQuote>? QuoteOverride { get; init; }
        public Guid? FailCandidatesForBranchId { get; init; }
        public Guid? ThrowingBranchId { get; init; }
        public int CandidateCalls { get; private set; }
        public int FailedBranchCalls { get; private set; }
        public List<int> PreviewBatchSizes { get; } = [];
        public Guid? LastStoreId { get; private set; }
        public Guid? LastBranchId { get; private set; }

        public Task<EngagementAmazingCandidatesResult> GetAmazingProductCandidatesAsync(
            Guid customerId,
            IReadOnlyList<Guid> customerCategoryIds,
            IReadOnlyList<Guid> storeCategoryIds,
            IReadOnlyList<string> couponCodes,
            Guid? storeId = null,
            Guid? vendorBranchId = null,
            int page = 1,
            int pageSize = 100,
            CancellationToken cancellationToken = default)
        {
            if (ThrowingBranchId is Guid throwingBranch && vendorBranchId == throwingBranch)
            {
                throw new InvalidOperationException("Branch discount candidates failed.");
            }

            if (FailCandidatesForBranchId is Guid failingBranch && vendorBranchId == failingBranch)
            {
                FailedBranchCalls++;
                return Task.FromResult(EngagementAmazingCandidatesResult.Failed());
            }

            CandidateCalls++;
            LastStoreId = storeId;
            LastBranchId = vendorBranchId;
            return Task.FromResult(new EngagementAmazingCandidatesResult(
                true,
                candidates,
                [
                    .. combos.Select(candidate => new EngagementComboCandidate(
                        candidate.DiscountId,
                        candidate.Name,
                        [
                            .. candidate.Products.Select(product =>
                                new EngagementComboProductRequirement(
                                    product.ProductId, product.Quantity, product.IsRequired, product.IsExact))
                        ],
                        candidate.MinimumDistinctProducts,
                        candidate.MaximumDistinctProducts))
                ],
                []));
        }

        public Task<EngagementCartPricingResult> PreviewCartPricesAsync(
            Guid? customerId,
            IReadOnlyList<Guid> customerCategoryIds,
            IReadOnlyList<Guid> storeCategoryIds,
            IReadOnlyList<EngagementCartPriceLine> lines,
            CancellationToken cancellationToken = default)
        {
            PreviewBatchSizes.Add(lines.Count);
            if (lines.Count > 100)
            {
                return Task.FromResult(new EngagementCartPricingResult(false, [], null));
            }

            return Task.FromResult(new EngagementCartPricingResult(
                true,
                [
                    .. lines.Select(line => new EngagementCartPricePreview(
                        line.ProductId,
                        line.Quantity >= 2 ? 10m : 0m,
                        SuggestTargets ? 2 : line.Quantity,
                        line.ItemId,
                        0,
                        0,
                        line.Quantity >= 2 ? 10m : 0m,
                        line.Quantity,
                        line.CorrelationId))
                ],
                null));
        }

        public Task<EngagementQuoteAlternativesResult> QuoteCartAlternativesAsync(
            Guid customerId,
            IReadOnlyList<Guid> customerCategoryIds,
            IReadOnlyList<Guid> storeCategoryIds,
            IReadOnlyList<string> couponCodes,
            IReadOnlyList<EngagementQuoteAlternative> alternatives,
            Guid? paymentMethodId = null,
            CancellationToken cancellationToken = default) =>
            Task.FromResult(new EngagementQuoteAlternativesResult(
                true,
                [
                    .. alternatives.Select(alternative =>
                        new EngagementQuoteAlternativeResult(alternative.Key, QuoteOverride?.Invoke(alternative.Lines) ?? Quote(alternative.Lines)))
                ]));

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

        public Task<EngagementCartPricingResult> PriceCartAsync(
            Guid? customerId,
            IReadOnlyList<Guid> customerCategoryIds,
            IReadOnlyList<Guid> storeCategoryIds,
            IReadOnlyList<string> couponCodes,
            IReadOnlyList<EngagementCartPriceLine> previewLines,
            IReadOnlyList<EngagementCartPriceLine> quoteLines,
            Guid? paymentMethodId = null,
            CancellationToken cancellationToken = default) =>
            throw new NotSupportedException();

        public Task<EngagementCartPricingResult> QuoteCartAsync(
            Guid customerId,
            IReadOnlyList<Guid> customerCategoryIds,
            IReadOnlyList<Guid> storeCategoryIds,
            IReadOnlyList<string> couponCodes,
            IReadOnlyList<EngagementCartPriceLine> lines,
            Guid? paymentMethodId = null,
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

        private static EngagementCartQuote Quote(IReadOnlyList<EngagementCartPriceLine> lines)
        {
            long subtotal = lines.Sum(line => line.UnitPriceMinorUnits * line.Quantity);
            long discount = lines.Any(line => line.Quantity >= 2) ? 10_000 : 0;
            IReadOnlyList<EngagementAppliedCartDiscount> applied = discount > 0
                ?
                [
                    new EngagementAppliedCartDiscount(
                        Guid.Parse("30000000-0000-0000-0000-000000000009"),
                        "Tier plan",
                        string.Empty,
                        discount,
                        0,
                        [new EngagementCartDiscountAllocation(lines[0].ItemId, discount)])
                ]
                : [];
            return new EngagementCartQuote(subtotal, discount, subtotal - discount, applied);
        }
    }

    private sealed class FakePricing : IPricingQueryApi, IPricingImportApi
    {
        public List<Guid[]> ResolveProductsRequestIds { get; } = [];
        public bool FailProductOffers { get; set; }
        public Guid? OtherBranchProductId { get; init; }

        public Task<Result<IReadOnlyList<PricingResolvedProductOffer>>> ResolveProductOffersAsync(
            Guid customerId,
            Guid storeId,
            IReadOnlyList<PricingProductOfferLine> lines,
            string accessToken,
            Guid userId = default,
            bool isVisitorSession = false,
            CancellationToken cancellationToken = default)
        {
            ResolveProductsRequestIds.Add([.. lines.Select(line => line.ProductId)]);
            if (FailProductOffers)
            {
                return Task.FromResult(Result.Failure<IReadOnlyList<PricingResolvedProductOffer>>(
                    Error.Problem("Pricing.Unavailable", "Pricing unavailable.")));
            }

            return Task.FromResult(Result.Success<IReadOnlyList<PricingResolvedProductOffer>>(
            [
                .. lines.Select(line => new PricingResolvedProductOffer(
                    line.ProductId,
                    line.Quantity,
                    Quote(line.ProductId, Harness.VendorProductId(line.ProductId)),
                    null))
            ]));
        }

        public Task<Result<PricingVerifiedOffer>> ResolveVerifiedOfferAsync(
            Guid vendorProductId,
            int quantity,
            Guid customerId,
            Guid? storeId,
            string accessToken,
            Guid userId = default,
            bool isVisitorSession = false,
            CancellationToken cancellationToken = default)
        {
            Guid productId = ProductByVendorProduct(vendorProductId);
            return Task.FromResult(Result.Success(Quote(productId, vendorProductId)));
        }

        public async Task<Result<IReadOnlyList<PricingVerifiedOffer>>> ResolveVerifiedOffersAsync(
            Guid customerId,
            Guid storeId,
            IReadOnlyList<PricingVerifiedOfferRequest> items,
            string accessToken,
            Guid userId = default,
            bool isVisitorSession = false,
            CancellationToken cancellationToken = default)
        {
            var quotes = new List<PricingVerifiedOffer>(items.Count);
            foreach (PricingVerifiedOfferRequest item in items)
            {
                Result<PricingVerifiedOffer> quote = await ResolveVerifiedOfferAsync(
                    item.VendorProductId,
                    item.Quantity,
                    customerId,
                    storeId,
                    accessToken,
                    cancellationToken: cancellationToken);
                if (quote.IsFailure)
                {
                    return Result.Failure<IReadOnlyList<PricingVerifiedOffer>>(quote.Error);
                }

                quotes.Add(quote.Value);
            }

            return quotes;
        }



        public Task<IReadOnlyList<PricingVendorListPrice>> GetVendorListPricesAsync(
            IReadOnlyList<PricingVendorListPriceItem> items,
            Guid? vendorId = null,
            Guid? customerId = null,
            Guid? storeId = null,
            Guid userId = default,
            bool isVisitorSession = false,
            CancellationToken cancellationToken = default) =>
            throw new NotSupportedException();

        public Task<IReadOnlyList<PricingVendorListPrice>> GetVendorListPricesAsync(
            IReadOnlyList<PricingVendorListPriceItem> items,
            Guid? vendorId,
            Guid? customerId,
            Guid? storeId,
            IReadOnlyCollection<Guid> allowedVendorBranchIds,
            Guid userId = default,
            bool isVisitorSession = false,
            CancellationToken cancellationToken = default) =>
            throw new NotSupportedException();

        public Task<IReadOnlyList<Guid>> GetActiveProductIdsForBranchesAsync(
            IReadOnlyCollection<Guid> vendorBranchIds,
            IReadOnlyCollection<Guid> productIds,
            CancellationToken cancellationToken = default) =>
            throw new NotSupportedException();

        public Task<IReadOnlyList<Guid>> GetActiveProductIdsForVendorAsync(
            Guid vendorId,
            CancellationToken cancellationToken = default) =>
            throw new NotSupportedException();

        public Task<IReadOnlyList<PricingActiveBranchProduct>> GetActiveVendorOffersAsync(
            Guid vendorId,
            IReadOnlyCollection<Guid> productIds,
            CancellationToken cancellationToken = default) =>
            throw new NotSupportedException();

        public Task<PricingBranchProductIdsLookup> GetActiveProductIdsForBranchAsync(
            Guid vendorBranchId,
            CancellationToken cancellationToken = default) =>
            throw new NotSupportedException();

        public Task<IReadOnlyList<PricingActiveBranchProduct>> GetActiveBranchProductsAsync(
            IReadOnlyCollection<Guid> vendorBranchIds,
            CancellationToken cancellationToken = default) =>
            throw new NotSupportedException();

        public Task<IReadOnlyList<PricingActiveBranchProduct>> GetActiveBranchProductsAsync(
            IReadOnlyCollection<Guid> vendorBranchIds,
            IReadOnlyCollection<Guid> productIds,
            CancellationToken cancellationToken = default) =>
            throw new NotSupportedException();

        public Task<IReadOnlyList<VendorLookup>> GetVendorsAsync(CancellationToken cancellationToken = default) =>
            throw new NotSupportedException();

        internal static Guid ProductByVendorProduct(Guid vendorProductId) => vendorProductId switch
        {
            _ when vendorProductId == Harness.VendorProductId(ExistingProduct) => ExistingProduct,
            _ when vendorProductId == Harness.VendorProductId(ValidProduct) => ValidProduct,
            _ when vendorProductId == Harness.VendorProductId(BlockedProduct) => BlockedProduct,
            _ => DeniedProduct
        };

        private PricingVerifiedOffer Quote(Guid productId, Guid vendorProductId) => new(
            vendorProductId,
            productId,
            VendorId,
            productId == OtherBranchProductId ? OtherBranchId : BranchId,
            Guid.Parse("60000000-0000-0000-0000-000000000001"),
            100_000m,
            90_000m,
            "test",
            "reference",
            "Vendor",
            "IRR",
            DateTime.UtcNow,
            DateTime.UtcNow.AddDays(-1),
            null,
            null,
            null,
            null);
    
        public Task<ImportPricingVendorPricesResponse> ImportVendorPricesAsync(
            ImportPricingVendorPricesRequest request,
            CancellationToken cancellationToken = default) =>
            throw new NotSupportedException();
        public Task<ImportPricingVendorProductsResponse> ImportVendorProductsAsync(
            ImportPricingVendorProductsRequest request,
            CancellationToken cancellationToken = default) =>
            throw new NotSupportedException();
    }

    private sealed class FakeInventory : IInventoryAvailabilityApi
    {
        public List<Guid> RequestedProductIds { get; } = [];
        public Guid? OutOfStockProductId { get; init; }
        public Guid? FailProductId { get; init; }

        public Task<Result<decimal>> GetAvailableQuantityAsync(
            Guid productId,
            Guid storeId,
            Guid? vendorBranchId = null,
            CancellationToken cancellationToken = default)
        {
            RequestedProductIds.Add(productId);
            if (productId == FailProductId)
            {
                return Task.FromResult(Result.Failure<decimal>(
                    Error.Problem("Inventory.LookupFailed", "Inventory lookup failed.")));
            }

            return Task.FromResult(Result.Success(productId == OutOfStockProductId ? 0m : 1_000m));
        }

        public Task<IReadOnlyDictionary<Guid, bool>> GetPositiveStockMapAsync(
            Guid storeId,
            IReadOnlyList<InventoryBranchProductScope> branchProducts,
            CancellationToken cancellationToken = default) =>
            throw new NotSupportedException();
    }

}
