using OrderPro.Modules.SalesAi.Domain.Decisions;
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
        var handler = new OpenSalesOpportunityCommandHandler(store, store, store, new FixedClock(FixedNow), catalog);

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
        var handler = new OpenSalesOpportunityCommandHandler(store, store, store, new FixedClock(FixedNow), catalog);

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
        var handler = new ApplyOfferToCartCommandHandler(fixture.Store, fixture.Store, fixture.Store, fixture.Store,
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
        var handler = new PrepareVisitDraftCommandHandler(store, store, store, store,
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
                Handler = new ProposeOfferCommandHandler(store, store, store, store, store, new FixedClock(FixedNow), catalog, purchasability),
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

    private sealed class FakeCatalog : ICatalogQueryApi
    {
        public Dictionary<Guid, CatalogProductLookupItem> Products { get; } = [];
        public bool LookupFails { get; set; }

        public Task<Result<CatalogProductDiscountFacts>> GetProductDiscountFactsAsync(Guid productId, Guid customerId, Guid storeId, Guid userId, CancellationToken cancellationToken = default) =>
            Task.FromResult(Result.Success(new CatalogProductDiscountFacts(productId, "کالا", "SKU", "عدد", 1, 0, 1, 1, 0, [], null, null, Products[productId].VendorId ?? Guid.Empty)));


        public Task<IReadOnlyList<CatalogProductLookupItem>> LookupProductsAsync(IReadOnlyCollection<Guid> productIds, CancellationToken cancellationToken = default) =>
            Task.FromResult<IReadOnlyList<CatalogProductLookupItem>>([.. productIds.Where(Products.ContainsKey).Select(id => Products[id])]);

        public Task<Result<IReadOnlyList<CatalogProductLookupItem>>> LookupProductsResultAsync(IReadOnlyCollection<Guid> productIds, CancellationToken cancellationToken = default) =>
            LookupFails
                ? Task.FromResult(Result.Failure<IReadOnlyList<CatalogProductLookupItem>>(SalesAiErrors.ProductLookupUnknown))
                : Task.FromResult(Result.Success<IReadOnlyList<CatalogProductLookupItem>>([.. productIds.Where(Products.ContainsKey).Select(id => Products[id])]));
    }

    private sealed class FakeCustomers(Guid branchId, Guid vendorId) : ICustomerDirectoryApi, ICustomerStoreAccessApi
    {
        public CustomerStorefrontAudienceStatus Status { get; set; } = CustomerStorefrontAudienceStatus.Accessible;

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
    
        Task<Result> ICustomerDirectoryApi.EnsureRegisteredCustomerAsync(Guid userId, string firstName, string lastName, string mobile, string nationalCode, CancellationToken cancellationToken) => throw new NotSupportedException();
        Task<IReadOnlyList<Guid>> ICustomerDirectoryApi.FindNearbyActiveStoreIdsAsync(Guid originStoreId, double radiusKilometers, int maxCandidates, CancellationToken cancellationToken) => throw new NotSupportedException();
        Task<IReadOnlyList<Guid>> ICustomerDirectoryApi.GetAssignedVendorIdsForStoreAsync(Guid storeId, CancellationToken cancellationToken) => throw new NotSupportedException();
        Task<IReadOnlyDictionary<Guid, string>> ICustomerDirectoryApi.GetStoreNamesAsync(IReadOnlyList<Guid> storeIds, CancellationToken cancellationToken) => throw new NotSupportedException();
        Task<Result<IReadOnlyDictionary<Guid, string>>> ICustomerDirectoryApi.LookupCustomerNamesAsync(IReadOnlyList<Guid> customerIds, CancellationToken cancellationToken) => throw new NotSupportedException();
        Task<Result<IReadOnlyDictionary<Guid, string>>> ICustomerDirectoryApi.LookupStoreNamesAsync(IReadOnlyList<Guid> storeIds, CancellationToken cancellationToken) => throw new NotSupportedException();
        Task<Result<IReadOnlyList<Guid>>> ICustomerDirectoryApi.LookupStoreVendorBranchIdsAsync(Guid storeId, CancellationToken cancellationToken) => throw new NotSupportedException();
        Task<bool> ICustomerStoreAccessApi.CanAccessFinancialScopeAsync(Guid userId, Guid customerId, CancellationToken cancellationToken) => throw new NotSupportedException();
        Task<bool> ICustomerStoreAccessApi.CanAccessStoreOrderHistoryAsync(Guid userId, Guid customerId, Guid storeId, CancellationToken cancellationToken) => throw new NotSupportedException();
        Task<Result<bool>> ICustomerStoreAccessApi.CheckStoreAccessAsync(Guid userId, Guid customerId, Guid storeId, CancellationToken cancellationToken) => throw new NotSupportedException();
        Task<Result> ICustomerStoreAccessApi.EnsurePricingScopeAsync(Guid? customerId, Guid? storeId, Guid userId, CancellationToken cancellationToken) => throw new NotSupportedException();
        Task<CustomerDiscountAudienceLookup> ICustomerStoreAccessApi.GetDiscountAudienceAsync(Guid userId, Guid customerId, Guid? storeId, bool delegated, CancellationToken cancellationToken) => throw new NotSupportedException();
        Task<Result<CustomerDiscountCategories>> ICustomerStoreAccessApi.GetDiscountCategoriesAsync(Guid userId, Guid customerId, Guid? storeId, CancellationToken cancellationToken) => throw new NotSupportedException();
        Task<VendorBranchAccessRequestStatus?> ICustomerStoreAccessApi.GetLatestVendorBranchAccessRequestStatusAsync(Guid storeId, Guid customerId, Guid vendorId, CancellationToken cancellationToken) => throw new NotSupportedException();
        Task<Result<IReadOnlyList<Guid>>> ICustomerStoreAccessApi.GetOrderableVendorBranchIdsAsync(Guid userId, Guid customerId, Guid storeId, bool delegated, CancellationToken cancellationToken) => throw new NotSupportedException();
        Task<Result<CustomerStorefrontAudience>> ICustomerStoreAccessApi.GetStorefrontAudienceForUserAsync(Guid userId, Guid customerId, Guid storeId, CancellationToken cancellationToken) => throw new NotSupportedException();
        Task<Result<VendorBranchAccessRequestStatus?>> ICustomerStoreAccessApi.LookupVendorBranchAccessRequestStatusAsync(Guid storeId, Guid customerId, Guid vendorId, CancellationToken cancellationToken) => throw new NotSupportedException();
        Task<Result<bool>> ICustomerStoreAccessApi.ValidateActiveResourceScopeAsync(Guid customerId, Guid? storeId, CancellationToken cancellationToken) => throw new NotSupportedException();
    }

    private sealed class FakePricing : IPricingQueryApi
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

    private sealed class FakeInventory : IInventoryAvailabilityApi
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

    private sealed class FakeSalesStore : ISalesDecisionCommandRepository, IPersonalizedOfferCommandRepository, IPersonalizedOfferEventCommandRepository, ISalesOpportunityCommandRepository, ISalesPolicyCommandRepository, IVisitSlotCommandRepository, IDailySalesBriefingCommandRepository, IUnitOfWork
    {
        public List<SalesDecision> Decisions { get; } = [];
        public List<PersonalizedOffer> Offers { get; } = [];
        public List<VisitSlot> Visits { get; } = [];
        public List<SalesOpportunity> Opportunities { get; } = [];

        public Task SaveChangesAsync(CancellationToken cancellationToken = default) => Task.CompletedTask;
        public List<PersonalizedOfferEvent> OfferEvents { get; } = [];
        public Task<IReadOnlyList<SalesOpportunity>> ListOpenOpportunitiesAsync(Guid customerId, CancellationToken cancellationToken) =>
            Task.FromResult<IReadOnlyList<SalesOpportunity>>([.. Opportunities.Where(item => item.CustomerId == customerId)]);
        public Task<IReadOnlyList<SalesPolicy>> ListPoliciesAsync(CancellationToken cancellationToken) => Task.FromResult<IReadOnlyList<SalesPolicy>>([]);
        public Task<int> CountOffersForCustomerOnUtcDateAsync(Guid customerId, DateTime utcDayStart, DateTime utcDayEnd, CancellationToken cancellationToken) => Task.FromResult(0);

        Task<SalesDecision?> IGenericCommandRepository<SalesDecision, Guid>.GetByIdAsync(Guid id, CancellationToken cancellationToken) => Task.FromResult(Decisions.FirstOrDefault(x => x.Id == id));
        Task<bool> IGenericCommandRepository<SalesDecision, Guid>.ExistsAsync(System.Linq.Expressions.Expression<Func<SalesDecision, bool>> predicate, CancellationToken cancellationToken) => throw new NotSupportedException();
        void IGenericCommandRepository<SalesDecision, Guid>.Add(SalesDecision entity) => Decisions.Add(entity);
        void IGenericCommandRepository<SalesDecision, Guid>.Delete(SalesDecision entity) => throw new NotSupportedException();
        Task<PersonalizedOffer?> IGenericCommandRepository<PersonalizedOffer, Guid>.GetByIdAsync(Guid id, CancellationToken cancellationToken) => Task.FromResult(Offers.FirstOrDefault(x => x.Id == id));
        Task<bool> IGenericCommandRepository<PersonalizedOffer, Guid>.ExistsAsync(System.Linq.Expressions.Expression<Func<PersonalizedOffer, bool>> predicate, CancellationToken cancellationToken) => throw new NotSupportedException();
        void IGenericCommandRepository<PersonalizedOffer, Guid>.Add(PersonalizedOffer entity) => Offers.Add(entity);
        void IGenericCommandRepository<PersonalizedOffer, Guid>.Delete(PersonalizedOffer entity) => throw new NotSupportedException();
        Task<PersonalizedOfferEvent?> IGenericCommandRepository<PersonalizedOfferEvent, Guid>.GetByIdAsync(Guid id, CancellationToken cancellationToken) => Task.FromResult<PersonalizedOfferEvent?>(null);
        Task<bool> IGenericCommandRepository<PersonalizedOfferEvent, Guid>.ExistsAsync(System.Linq.Expressions.Expression<Func<PersonalizedOfferEvent, bool>> predicate, CancellationToken cancellationToken) => throw new NotSupportedException();
        void IGenericCommandRepository<PersonalizedOfferEvent, Guid>.Add(PersonalizedOfferEvent entity) => OfferEvents.Add(entity);
        void IGenericCommandRepository<PersonalizedOfferEvent, Guid>.Delete(PersonalizedOfferEvent entity) => throw new NotSupportedException();
        Task<SalesOpportunity?> IGenericCommandRepository<SalesOpportunity, Guid>.GetByIdAsync(Guid id, CancellationToken cancellationToken) => Task.FromResult(Opportunities.FirstOrDefault(x => x.Id == id));
        Task<bool> IGenericCommandRepository<SalesOpportunity, Guid>.ExistsAsync(System.Linq.Expressions.Expression<Func<SalesOpportunity, bool>> predicate, CancellationToken cancellationToken) => throw new NotSupportedException();
        void IGenericCommandRepository<SalesOpportunity, Guid>.Add(SalesOpportunity entity) => Opportunities.Add(entity);
        void IGenericCommandRepository<SalesOpportunity, Guid>.Delete(SalesOpportunity entity) => throw new NotSupportedException();
        Task<SalesPolicy?> IGenericCommandRepository<SalesPolicy, Guid>.GetByIdAsync(Guid id, CancellationToken cancellationToken) => Task.FromResult<SalesPolicy?>(null);
        Task<bool> IGenericCommandRepository<SalesPolicy, Guid>.ExistsAsync(System.Linq.Expressions.Expression<Func<SalesPolicy, bool>> predicate, CancellationToken cancellationToken) => throw new NotSupportedException();
        void IGenericCommandRepository<SalesPolicy, Guid>.Add(SalesPolicy entity) => throw new NotSupportedException();
        void IGenericCommandRepository<SalesPolicy, Guid>.Delete(SalesPolicy entity) => throw new NotSupportedException();
        Task<VisitSlot?> IGenericCommandRepository<VisitSlot, Guid>.GetByIdAsync(Guid id, CancellationToken cancellationToken) => Task.FromResult(Visits.FirstOrDefault(x => x.Id == id));
        Task<bool> IGenericCommandRepository<VisitSlot, Guid>.ExistsAsync(System.Linq.Expressions.Expression<Func<VisitSlot, bool>> predicate, CancellationToken cancellationToken) => throw new NotSupportedException();
        void IGenericCommandRepository<VisitSlot, Guid>.Add(VisitSlot entity) => Visits.Add(entity);
        void IGenericCommandRepository<VisitSlot, Guid>.Delete(VisitSlot entity) => throw new NotSupportedException();
        Task<DailySalesBriefing?> IGenericCommandRepository<DailySalesBriefing, Guid>.GetByIdAsync(Guid id, CancellationToken cancellationToken) => Task.FromResult<DailySalesBriefing?>(null);
        Task<bool> IGenericCommandRepository<DailySalesBriefing, Guid>.ExistsAsync(System.Linq.Expressions.Expression<Func<DailySalesBriefing, bool>> predicate, CancellationToken cancellationToken) => throw new NotSupportedException();
        void IGenericCommandRepository<DailySalesBriefing, Guid>.Add(DailySalesBriefing entity) => throw new NotSupportedException();
        void IGenericCommandRepository<DailySalesBriefing, Guid>.Delete(DailySalesBriefing entity) => throw new NotSupportedException();
        public Task DeleteForOfferAsync(Guid offerId, CancellationToken cancellationToken) => throw new NotSupportedException();
        public Task<DailySalesBriefing?> GetForVisitorAsync(Guid visitorUserId, DateOnly briefingDate, CancellationToken cancellationToken) => throw new NotSupportedException();
    }
}