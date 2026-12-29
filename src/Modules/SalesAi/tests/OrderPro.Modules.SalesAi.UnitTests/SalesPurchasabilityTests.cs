using System.Text.Json;
using OrderPro.BuildingBlocks.Application.Clock;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.Catalog.PublicApi;
using OrderPro.Modules.Customers.PublicApi;
using OrderPro.Modules.Inventory.PublicApi;
using OrderPro.Modules.Pricing.PublicApi;
using OrderPro.Modules.SalesAi.Application.Abstractions.Data;
using OrderPro.Modules.SalesAi.Application.Abstractions.Ordering;
using OrderPro.Modules.SalesAi.Application.Offers;
using OrderPro.Modules.SalesAi.Application.Offers.Commands.ApplyOfferToCart;
using OrderPro.Modules.SalesAi.Application.Offers.Commands.ProposeOffer;
using OrderPro.Modules.SalesAi.Application.Opportunities;
using OrderPro.Modules.SalesAi.Application.Opportunities.Commands.OpenSalesOpportunity;
using OrderPro.Modules.SalesAi.Application.Visits.Commands.PrepareVisitDraft;
using OrderPro.Modules.SalesAi.Application.Policies;
using OrderPro.Modules.SalesAi.Domain;
using OrderPro.Modules.SalesAi.Domain.Briefings;
using OrderPro.Modules.SalesAi.Domain.Offers;
using OrderPro.Modules.SalesAi.Domain.Opportunities;
using OrderPro.Modules.SalesAi.Domain.Policies;
using OrderPro.Modules.SalesAi.Domain.Roi;
using OrderPro.Modules.SalesAi.Domain.Visits;

namespace OrderPro.Modules.SalesAi.UnitTests;

public sealed class SalesPurchasabilityTests
{
    private static readonly DateTime FixedNow = new(2026, 12, 29, 9, 0, 0, DateTimeKind.Utc);

    [Fact]
    public async Task Opportunity_requires_catalog_existence_and_does_not_call_it_orderable()
    {
        var store = new FakeSalesStore();
        var catalog = new FakeCatalog();
        var productId = Guid.NewGuid();
        var handler = new OpenSalesOpportunityCommandHandler(store, store, new FixedClock(FixedNow), catalog);

        Result<Guid> missing = await handler.Handle(
            new OpenSalesOpportunityCommand(Guid.NewGuid(), productId, "پیگیری", 1),
            TestContext.Current.CancellationToken);

        Assert.True(missing.IsFailure);
        Assert.Equal(SalesAiErrors.ProductNotInCatalog.Code, missing.Error.Code);
        Assert.DoesNotContain("orderable", store.Decisions[0].Reason, StringComparison.OrdinalIgnoreCase);

        catalog.Products[productId] = Product(productId);
        Result<Guid> exists = await handler.Handle(
            new OpenSalesOpportunityCommand(Guid.NewGuid(), productId, "پیگیری", 1),
            TestContext.Current.CancellationToken);
        Assert.True(exists.IsSuccess);
    }

    [Fact]
    public async Task Opportunity_lookup_failure_is_unknown_not_missing()
    {
        var store = new FakeSalesStore();
        var catalog = new FakeCatalog { LookupFails = true };
        var handler = new OpenSalesOpportunityCommandHandler(store, store, new FixedClock(FixedNow), catalog);

        Result<Guid> result = await handler.Handle(
            new OpenSalesOpportunityCommand(Guid.NewGuid(), Guid.NewGuid(), "پیگیری", 1),
            TestContext.Current.CancellationToken);

        Assert.Equal(SalesAiErrors.ProductLookupUnknown.Code, result.Error.Code);
    }

    [Fact]
    public async Task Store_offer_without_supply_is_not_purchasable()
    {
        var fixture = PurchaseFixture.Create();
        fixture.Pricing.Offer = null;

        Result<Guid> result = await fixture.ProposeAsync();

        Assert.Equal(SalesAiErrors.ProductNotOrderable.Code, result.Error.Code);
        Assert.Empty(fixture.Store.Offers);
    }

    [Fact]
    public async Task Offer_without_store_only_requires_catalog_existence()
    {
        var fixture = PurchaseFixture.Create();
        fixture.Pricing.Offer = null;

        Result<Guid> result = await fixture.Handler.Handle(
            new ProposeOfferCommand(fixture.CustomerId, fixture.ProductId, 1000m, SuggestedQuantity: 1),
            TestContext.Current.CancellationToken);

        Assert.True(result.IsSuccess);
        Assert.Equal(0, fixture.Pricing.Calls);
    }

    [Fact]
    public async Task Other_branch_supply_is_not_purchasable()
    {
        var fixture = PurchaseFixture.Create();
        fixture.Pricing.Offer = fixture.Pricing.Offer! with { VendorBranchId = Guid.NewGuid() };

        Result<Guid> result = await fixture.ProposeAsync();

        Assert.Equal(SalesAiErrors.ProductNotOrderable.Code, result.Error.Code);
    }

    [Fact]
    public async Task Inactive_or_unauthorized_store_is_not_purchasable()
    {
        var fixture = PurchaseFixture.Create();
        fixture.Customers.Status = CustomerStorefrontAudienceStatus.StoreNotAllowed;

        Result<Guid> result = await fixture.ProposeAsync();

        Assert.Equal(SalesAiErrors.ProductNotOrderable.Code, result.Error.Code);
    }

    [Fact]
    public async Task Unauthorized_customer_is_not_purchasable()
    {
        var fixture = PurchaseFixture.Create();
        fixture.Customers.Status = CustomerStorefrontAudienceStatus.CustomerNotFound;

        Result<Guid> result = await fixture.ProposeAsync();

        Assert.Equal(SalesAiErrors.ProductNotOrderable.Code, result.Error.Code);
        Assert.Empty(fixture.Store.Offers);
    }

    [Fact]
    public async Task Zero_store_stock_is_not_purchasable()
    {
        var fixture = PurchaseFixture.Create();
        fixture.Inventory.Quantity = 0;

        Result<Guid> result = await fixture.ProposeAsync();

        Assert.Equal(SalesAiErrors.ProductNotOrderable.Code, result.Error.Code);
    }

    [Fact]
    public async Task Stock_lookup_failure_is_unknown_not_zero()
    {
        var fixture = PurchaseFixture.Create();
        fixture.Inventory.Fail = true;

        Result<Guid> result = await fixture.ProposeAsync();

        Assert.Equal(SalesAiErrors.PurchasabilityUnknown.Code, result.Error.Code);
    }

    [Fact]
    public async Task Confirmed_store_supply_can_be_proposed()
    {
        var fixture = PurchaseFixture.Create();

        Result<Guid> result = await fixture.ProposeAsync();

        Assert.True(result.IsSuccess);
    }

    [Fact]
    public async Task Apply_rechecks_store_purchasability_and_does_not_add_when_stock_is_unknown()
    {
        var fixture = PurchaseFixture.Create();
        Result<Guid> proposed = await fixture.ProposeAsync();
        Assert.True(proposed.IsSuccess);
        fixture.Inventory.Fail = true;
        var cart = new FakeCart();
        var handler = new ApplyOfferToCartCommandHandler(
            fixture.Store,
            fixture.Store,
            new FixedClock(FixedNow),
            cart,
            fixture.Purchasability);

        Result applied = await handler.Handle(
            new ApplyOfferToCartCommand(proposed.Value, fixture.StoreId, "apply-1", fixture.CustomerId, fixture.UserId),
            TestContext.Current.CancellationToken);

        Assert.Equal(SalesAiErrors.PurchasabilityUnknown.Code, applied.Error.Code);
        Assert.Equal(0, cart.Calls);
        Assert.Equal(OfferStatus.Proposed, fixture.Store.Offers[0].Status);
    }

    [Fact]
    public async Task Visit_draft_without_store_does_not_mark_lines_orderable()
    {
        var store = new FakeSalesStore();
        var productId = Guid.NewGuid();
        VisitSlot visit = VisitSlot.Schedule(Guid.NewGuid(), Guid.NewGuid(), FixedNow, FixedNow.AddHours(1)).Value;
        store.Visits.Add(visit);
        store.Opportunities.Add(SalesOpportunity.Open(visit.CustomerId!.Value, productId, "فرصت", 1, FixedNow).Value);
        var catalog = new FakeCatalog();
        catalog.Products[productId] = Product(productId);
        var handler = new PrepareVisitDraftCommandHandler(
            store,
            store,
            new FixedClock(FixedNow),
            catalog,
            PurchaseFixture.Create().Purchasability);

        Result draftResult = await handler.Handle(new PrepareVisitDraftCommand(visit.Id, null), TestContext.Current.CancellationToken);

        Assert.True(draftResult.IsSuccess);
        using var document = JsonDocument.Parse(visit.DraftLinesJson);
        JsonElement line = document.RootElement[0];
        Assert.True(line.GetProperty("catalogPresent").GetBoolean());
        Assert.False(line.GetProperty("orderable").GetBoolean());
        Assert.Equal("draft_without_store", line.GetProperty("purchaseStatus").GetString());
    }

    [Fact]
    public void Policy_evaluator_still_bounds_negotiated_discount_only()
    {
        SalesPolicyRules rules = new("cap", 1, 15m, null);
        (decimal price, decimal discount) = SalesPolicyEvaluator.BoundOfferPrice(rules, 1000m, 700m, 30m);
        Assert.Equal(850m, price);
        Assert.Equal(15m, discount);
    }

    private static CatalogProductLookupItem Product(Guid productId, Guid? vendorId = null) =>
        new(productId, "کالا", "SKU", 1, 0, 1, 1000m, VendorId: vendorId ?? Guid.NewGuid(), IsActive: true);

    private sealed class PurchaseFixture
    {
        public required FakeSalesStore Store { get; init; }
        public required FakeCatalog Catalog { get; init; }
        public required FakeCustomers Customers { get; init; }
        public required FakePricing Pricing { get; init; }
        public required FakeInventory Inventory { get; init; }
        public required StoreProductPurchasability Purchasability { get; init; }
        public required ProposeOfferCommandHandler Handler { get; init; }
        public Guid CustomerId { get; init; }
        public Guid StoreId { get; init; }
        public Guid UserId { get; init; }
        public Guid ProductId { get; init; }

        public static PurchaseFixture Create()
        {
            var customerId = Guid.NewGuid();
            var storeId = Guid.NewGuid();
            var userId = Guid.NewGuid();
            var productId = Guid.NewGuid();
            var vendorId = Guid.NewGuid();
            var branchId = Guid.NewGuid();
            var catalog = new FakeCatalog();
            catalog.Products[productId] = Product(productId, vendorId);
            var customers = new FakeCustomers(branchId, vendorId);
            var pricing = new FakePricing
            {
                Offer = new PricingVerifiedOffer(
                    Guid.NewGuid(), productId, vendorId, branchId, Guid.NewGuid(), 1000m, 800m,
                    "offer", "ref", "vendor", "IRR", FixedNow, FixedNow.AddDays(-1), FixedNow.AddDays(2), 1, null, null)
            };
            var inventory = new FakeInventory { Quantity = 5 };
            var purchasability = new StoreProductPurchasability(customers, catalog, pricing, inventory, new FixedClock(FixedNow));
            var store = new FakeSalesStore();
            return new PurchaseFixture
            {
                Store = store,
                Catalog = catalog,
                Customers = customers,
                Pricing = pricing,
                Inventory = inventory,
                Purchasability = purchasability,
                Handler = new ProposeOfferCommandHandler(store, store, new FixedClock(FixedNow), catalog, purchasability),
                CustomerId = customerId,
                StoreId = storeId,
                UserId = userId,
                ProductId = productId
            };
        }

        public Task<Result<Guid>> ProposeAsync() =>
            Handler.Handle(
                new ProposeOfferCommand(CustomerId, ProductId, 900m, StoreId: StoreId, UserId: UserId, SuggestedQuantity: 1),
                TestContext.Current.CancellationToken);
    }

    private sealed class FixedClock(DateTime utcNow) : IDateTimeProvider
    {
        public DateTime UtcNow { get; } = utcNow;
        public DateTime Now => UtcNow;
    }

    private sealed class FakeCatalog : ICatalogApi
    {
        public Dictionary<Guid, CatalogProductLookupItem> Products { get; } = [];
        public bool LookupFails { get; set; }

        public Task<Result<CatalogProductDiscountFacts>> GetProductDiscountFactsAsync(Guid productId, Guid customerId, Guid storeId, Guid userId, CancellationToken cancellationToken = default) =>
            Task.FromResult(Result.Success(new CatalogProductDiscountFacts(productId, "کالا", "SKU", "عدد", 1, 0, 1, 1, 0, [], null, null, Products[productId].VendorId ?? Guid.Empty)));

        public Task<ImportCatalogProductsResponse> ImportProductsAsync(ImportCatalogProductsRequest request, CancellationToken cancellationToken = default) => throw new NotSupportedException();
        public Task<ImportCatalogBrandsResponse> ImportBrandsAsync(ImportCatalogBrandsRequest request, CancellationToken cancellationToken = default) => throw new NotSupportedException();
        public Task<ImportCatalogCategoriesResponse> ImportCategoriesAsync(ImportCatalogCategoriesRequest request, CancellationToken cancellationToken = default) => throw new NotSupportedException();
        public Task<ImportCatalogProductCategoriesResponse> ImportProductCategoriesAsync(ImportCatalogProductCategoriesRequest request, CancellationToken cancellationToken = default) => throw new NotSupportedException();

        public Task<IReadOnlyList<CatalogProductLookupItem>> LookupProductsAsync(IReadOnlyCollection<Guid> productIds, CancellationToken cancellationToken = default) =>
            Task.FromResult<IReadOnlyList<CatalogProductLookupItem>>([.. productIds.Where(Products.ContainsKey).Select(id => Products[id])]);

        public Task<Result<IReadOnlyList<CatalogProductLookupItem>>> LookupProductsResultAsync(IReadOnlyCollection<Guid> productIds, CancellationToken cancellationToken = default) =>
            LookupFails
                ? Task.FromResult(Result.Failure<IReadOnlyList<CatalogProductLookupItem>>(SalesAiErrors.ProductLookupUnknown))
                : Task.FromResult(Result.Success<IReadOnlyList<CatalogProductLookupItem>>([.. productIds.Where(Products.ContainsKey).Select(id => Products[id])]));
    }

    private sealed class FakeCustomers(Guid branchId, Guid vendorId) : ICustomerApi
    {
        public CustomerStorefrontAudienceStatus Status { get; set; } = CustomerStorefrontAudienceStatus.Accessible;

        public Task<ImportCustomersResponse> ImportCustomersAsync(ImportCustomersRequest request, CancellationToken cancellationToken = default) => throw new NotSupportedException();
        public Task<ImportStoresResponse> ImportStoresAsync(ImportStoresRequest request, CancellationToken cancellationToken = default) => throw new NotSupportedException();
        public Task<ImportStoreVendorBranchesResponse> ImportStoreVendorBranchesAsync(ImportStoreVendorBranchesRequest request, CancellationToken cancellationToken = default) => throw new NotSupportedException();
        public Task<IReadOnlyList<Guid>> GetStoreVendorBranchIdsAsync(Guid storeId, CancellationToken cancellationToken = default) => throw new NotSupportedException();
        public Task<bool> IsVendorAssignedToStoreAsync(Guid storeId, Guid vendorId, CancellationToken cancellationToken = default) => throw new NotSupportedException();
        public Task<bool> IsStoreAccessibleAsync(Guid userId, Guid customerId, Guid storeId, CancellationToken cancellationToken = default) => Task.FromResult(Status == CustomerStorefrontAudienceStatus.Accessible);
        public Task<CustomerStorefrontAudienceLookup> GetStorefrontAudienceAsync(Guid userId, Guid customerId, Guid storeId, CancellationToken cancellationToken = default) =>
            Task.FromResult(new CustomerStorefrontAudienceLookup(Status, Status == CustomerStorefrontAudienceStatus.Accessible ? new CustomerStorefrontAudience(customerId, storeId, [], []) : null));
        public Task<Result<IReadOnlyList<CustomerOrderableBranch>>> GetOrderableBranchesAsync(Guid userId, Guid customerId, Guid storeId, bool delegated = false, CancellationToken cancellationToken = default) =>
            Task.FromResult(Result.Success<IReadOnlyList<CustomerOrderableBranch>>([new CustomerOrderableBranch(branchId, vendorId)]));
        public Task<IReadOnlyList<Guid>> GetAssignedCustomerCategoryIdsAsync(Guid customerId, CancellationToken cancellationToken = default) => throw new NotSupportedException();
        public Task<IReadOnlyList<Guid>> GetAssignedStoreCategoryIdsAsync(Guid storeId, CancellationToken cancellationToken = default) => throw new NotSupportedException();
        public Task<IReadOnlyDictionary<Guid, string>> GetCustomerNamesAsync(IReadOnlyList<Guid> customerIds, CancellationToken cancellationToken = default) => throw new NotSupportedException();
        public Task<IReadOnlyDictionary<Guid, string>> GetCustomerCategoryNamesAsync(IReadOnlyList<Guid> customerCategoryIds, CancellationToken cancellationToken = default) => throw new NotSupportedException();
        public Task<IReadOnlyDictionary<Guid, string>> GetStoreCategoryNamesAsync(IReadOnlyList<Guid> storeCategoryIds, CancellationToken cancellationToken = default) => throw new NotSupportedException();
    }

    private sealed class FakePricing : IPricingApi
    {
        public PricingVerifiedOffer? Offer { get; set; }
        public int Calls { get; private set; }

        public Task<Result<IReadOnlyList<PricingResolvedProductOffer>>> ResolveProductOffersAsync(Guid customerId, Guid storeId, IReadOnlyList<PricingProductOfferLine> lines, string accessToken, Guid userId = default, bool isVisitorSession = false, CancellationToken cancellationToken = default)
        {
            Calls++;
            PricingProductOfferLine line = lines[0];
            return Task.FromResult(Result.Success<IReadOnlyList<PricingResolvedProductOffer>>(
                [new PricingResolvedProductOffer(line.ProductId, line.Quantity, Offer, Offer is null ? "no_offer" : null)]));
        }

        public Task<ImportPricingVendorProductsResponse> ImportVendorProductsAsync(ImportPricingVendorProductsRequest request, CancellationToken cancellationToken = default) => throw new NotSupportedException();
        public Task<ImportPricingVendorPricesResponse> ImportVendorPricesAsync(ImportPricingVendorPricesRequest request, CancellationToken cancellationToken = default) => throw new NotSupportedException();
        public Task<IReadOnlyList<PricingVendorListPrice>> GetVendorListPricesAsync(IReadOnlyList<PricingVendorListPriceItem> items, Guid? vendorId = null, Guid? customerId = null, Guid? storeId = null, Guid userId = default, bool isVisitorSession = false, CancellationToken cancellationToken = default) => throw new NotSupportedException();
        public Task<IReadOnlyList<PricingVendorListPrice>> GetVendorListPricesAsync(IReadOnlyList<PricingVendorListPriceItem> items, Guid? vendorId, Guid? customerId, Guid? storeId, IReadOnlyCollection<Guid> allowedVendorBranchIds, Guid userId = default, bool isVisitorSession = false, CancellationToken cancellationToken = default) => throw new NotSupportedException();
        public Task<IReadOnlyList<Guid>> GetActiveProductIdsForBranchesAsync(IReadOnlyCollection<Guid> vendorBranchIds, IReadOnlyCollection<Guid> productIds, CancellationToken cancellationToken = default) => throw new NotSupportedException();
        public Task<IReadOnlyList<Guid>> GetActiveProductIdsForVendorAsync(Guid vendorId, CancellationToken cancellationToken = default) => throw new NotSupportedException();
        public Task<IReadOnlyList<PricingActiveBranchProduct>> GetActiveVendorOffersAsync(Guid vendorId, IReadOnlyCollection<Guid> productIds, CancellationToken cancellationToken = default) => throw new NotSupportedException();
        public Task<PricingBranchProductIdsLookup> GetActiveProductIdsForBranchAsync(Guid vendorBranchId, CancellationToken cancellationToken = default) => throw new NotSupportedException();
        public Task<IReadOnlyList<PricingActiveBranchProduct>> GetActiveBranchProductsAsync(IReadOnlyCollection<Guid> vendorBranchIds, CancellationToken cancellationToken = default) => throw new NotSupportedException();
        public Task<IReadOnlyList<PricingActiveBranchProduct>> GetActiveBranchProductsAsync(IReadOnlyCollection<Guid> vendorBranchIds, IReadOnlyCollection<Guid> productIds, CancellationToken cancellationToken = default) => throw new NotSupportedException();
        public Task<IReadOnlyList<VendorLookup>> GetVendorsAsync(CancellationToken cancellationToken = default) => throw new NotSupportedException();
    }

    private sealed class FakeInventory : IInventoryApi
    {
        public decimal Quantity { get; set; }
        public bool Fail { get; set; }

        public Task<IReadOnlyDictionary<Guid, bool>> GetPositiveStockMapAsync(Guid storeId, IReadOnlyList<InventoryBranchProductScope> branchProducts, CancellationToken cancellationToken = default) => throw new NotSupportedException();

        public Task<InventoryAvailabilityLookup> LookupAvailableQuantitiesAsync(Guid storeId, IReadOnlyCollection<InventoryAvailabilityKey> keys, CancellationToken cancellationToken = default)
        {
            if (Fail)
            {
                return Task.FromResult(new InventoryAvailabilityLookup(new Dictionary<InventoryAvailabilityKey, decimal>(), keys.ToHashSet()));
            }

            return Task.FromResult(new InventoryAvailabilityLookup(keys.ToDictionary(key => key, _ => Quantity), new HashSet<InventoryAvailabilityKey>()));
        }
    }

    private sealed class FakeCart : ISalesCartClient
    {
        public int Calls { get; private set; }

        public Task<bool> AddProductsAsync(
            Guid customerId,
            Guid storeId,
            IReadOnlyList<SalesCartLine> lines,
            string idempotencyKey,
            CancellationToken cancellationToken = default)
        {
            Calls++;
            return Task.FromResult(true);
        }
    }

    private sealed class FakeSalesStore : ISalesAiRepository, IUnitOfWork
    {
        public List<SalesDecision> Decisions { get; } = [];
        public List<PersonalizedOffer> Offers { get; } = [];
        public List<VisitSlot> Visits { get; } = [];
        public List<SalesOpportunity> Opportunities { get; } = [];

        public Task<int> SaveChangesAsync(CancellationToken cancellationToken = default) => Task.FromResult(1);
        public void AddDecision(SalesDecision decision) => Decisions.Add(decision);
        public void AddOffer(PersonalizedOffer offer) => Offers.Add(offer);
        public void AddOfferEvent(PersonalizedOfferEvent offerEvent) { }
        public void AddOpportunity(SalesOpportunity opportunity) => Opportunities.Add(opportunity);
        public Task<VisitSlot?> GetVisitAsync(Guid id, CancellationToken cancellationToken) => Task.FromResult(Visits.FirstOrDefault(item => item.Id == id));
        public Task<IReadOnlyList<SalesOpportunity>> ListOpenOpportunitiesAsync(Guid customerId, CancellationToken cancellationToken) =>
            Task.FromResult<IReadOnlyList<SalesOpportunity>>([.. Opportunities.Where(item => item.CustomerId == customerId)]);
        public Task<DailySalesBriefing?> GetBriefingByIdAsync(Guid id, CancellationToken cancellationToken) => Task.FromResult<DailySalesBriefing?>(null);
        public Task<IReadOnlyList<SalesPolicy>> ListPoliciesAsync(CancellationToken cancellationToken) => Task.FromResult<IReadOnlyList<SalesPolicy>>([]);
        public Task<int> CountOffersForCustomerOnUtcDateAsync(Guid customerId, DateTime utcDayStart, DateTime utcDayEnd, CancellationToken cancellationToken) => Task.FromResult(0);

        public void AddPolicy(SalesPolicy policy) => throw new NotSupportedException();
        public Task<SalesPolicy?> GetPolicyAsync(Guid id, CancellationToken cancellationToken) => throw new NotSupportedException();
        public void RemovePolicy(SalesPolicy policy) => throw new NotSupportedException();
        public Task<SalesOpportunity?> GetOpportunityAsync(Guid id, CancellationToken cancellationToken) => throw new NotSupportedException();
        public void RemoveOpportunity(SalesOpportunity opportunity) => throw new NotSupportedException();
        public Task<PersonalizedOffer?> GetOfferAsync(Guid id, CancellationToken cancellationToken) =>
            Task.FromResult(Offers.FirstOrDefault(item => item.Id == id));
        public void RemoveOffer(PersonalizedOffer offer) => throw new NotSupportedException();
        public Task<DailySalesBriefing?> GetBriefingAsync(Guid visitorUserId, DateOnly briefingDate, CancellationToken cancellationToken) => throw new NotSupportedException();
        public void AddBriefing(DailySalesBriefing briefing) => throw new NotSupportedException();
        public void AddVisit(VisitSlot visit) => throw new NotSupportedException();
        public void RemoveVisit(VisitSlot visit) => throw new NotSupportedException();
        public Task<IReadOnlyList<VisitSlot>> ListVisitsAsync(CancellationToken cancellationToken) => throw new NotSupportedException();
        public void RemoveBriefing(DailySalesBriefing briefing) => throw new NotSupportedException();
        public Task<IReadOnlyList<SalesOpportunity>> ListOpportunitiesAsync(CancellationToken cancellationToken, Guid? customerId = null, Guid? storeId = null) => throw new NotSupportedException();
        public Task<SalesRoi> GetRoiAsync(CancellationToken cancellationToken) => throw new NotSupportedException();
        public Task<IReadOnlyList<PersonalizedOffer>> ListOffersAsync(CancellationToken cancellationToken) => throw new NotSupportedException();
        public Task<IReadOnlyList<PersonalizedOfferEvent>> ListOfferEventsAsync(CancellationToken cancellationToken) => throw new NotSupportedException();
        public Task<IReadOnlyList<DailySalesBriefing>> ListBriefingsAsync(CancellationToken cancellationToken) => throw new NotSupportedException();
        public Task<IReadOnlyList<SalesDecision>> ListDecisionsAsync(CancellationToken cancellationToken) => throw new NotSupportedException();
    }
}