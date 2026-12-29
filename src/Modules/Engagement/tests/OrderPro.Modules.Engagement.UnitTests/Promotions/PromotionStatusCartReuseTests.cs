using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.Customers.PublicApi;
using OrderPro.Modules.Engagement.Application.Promotions.Queries.GetMobilePromotionStatus;
using OrderPro.Modules.Engagement.Application.Promotions.Queries.GetMobilePromotionStatuses;
using OrderPro.Modules.Ordering.PublicApi;

namespace OrderPro.Modules.Engagement.UnitTests.Promotions;

public sealed class PromotionStatusCartReuseTests
{
    [Fact]
    public async Task Batch_statuses_load_promotion_cart_once_for_many_ids()
    {
        var userId = Guid.NewGuid();
        var customerId = Guid.NewGuid();
        var storeId = Guid.NewGuid();
        var cartId = Guid.NewGuid();
        Guid[] promotionIds = [Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid()];
        var cartApi = new CountingPromotionCartApi(
            new PromotionCartSnapshot(cartId, "rv-1", [], [], [], PricingComplete: true));
        var customers = new StubCustomerApi(customerId, storeId);
        var evaluator = new CapturingEvaluator();

        var handler = new GetMobilePromotionStatusesQueryHandler(customers, cartApi, evaluator);
        Result<IReadOnlyList<MobilePromotionStatusBatchItem>> result = await handler.Handle(
            new GetMobilePromotionStatusesQuery(
                userId,
                customerId,
                storeId,
                promotionIds,
                cartId,
                "rv-client",
                "bearer"),
            TestContext.Current.CancellationToken);

        Assert.True(result.IsSuccess);
        Assert.Equal(1, cartApi.LatestCalls);
        Assert.Equal(1, evaluator.EvaluateCalls);
        Assert.Equal(3, evaluator.LastPromotionIds.Count);
        Assert.NotNull(evaluator.LastCart);
        Assert.Equal(3, result.Value.Count);
        Assert.Equal(promotionIds, result.Value.Select(item => item.PromotionId).ToArray());
    }

    [Fact]
    public void Batch_handler_does_not_dispatch_single_status_queries()
    {
        DirectoryInfo? dir = new(AppContext.BaseDirectory);
        string? source = null;
        while (dir is not null)
        {
            string candidate = Path.Combine(
                dir.FullName,
                "src",
                "Modules",
                "Engagement",
                "src",
                "OrderPro.Modules.Engagement.Application",
                "Promotions",
                "Queries",
                "GetMobilePromotionStatuses",
                "GetMobilePromotionStatusesQueryHandler.cs");
            if (File.Exists(candidate))
            {
                source = File.ReadAllText(candidate);
                break;
            }

            dir = dir.Parent;
        }

        Assert.NotNull(source);
        Assert.DoesNotContain("GetMobilePromotionStatusQuery", source);
        Assert.DoesNotContain("Task.WhenAll", source);
        Assert.Contains("EvaluateManyAsync", source);
    }

    [Fact]
    public void Shared_evaluator_does_not_reload_branch_products_per_promotion()
    {
        DirectoryInfo? dir = new(AppContext.BaseDirectory);
        string? source = null;
        while (dir is not null)
        {
            string candidate = Path.Combine(
                dir.FullName,
                "src",
                "Modules",
                "Engagement",
                "src",
                "OrderPro.Modules.Engagement.Application",
                "Promotions",
                "Queries",
                "GetMobilePromotionStatus",
                "PromotionStatusEvaluator.cs");
            if (File.Exists(candidate))
            {
                source = File.ReadAllText(candidate);
                break;
            }

            dir = dir.Parent;
        }

        Assert.NotNull(source);
        Assert.Contains("vendorsByProduct", source);
        Assert.Contains("EvaluateOne(", source);
        Assert.DoesNotContain("Task.WhenAll", source);
    }

    private sealed class CountingPromotionCartApi(PromotionCartSnapshot snapshot) : IOrderingPromotionCartApi
    {
        public int LatestCalls { get; private set; }

        public Task<Result<PromotionCartSnapshot>> GetAsync(
            Guid actorUserId,
            Guid customerId,
            Guid storeId,
            Guid cartId,
            string cartRowVersion,
            string bearerToken,
            Guid pricingUserId = default,
            bool isVisitorSession = false,
            CancellationToken cancellationToken = default) =>
            throw new NotSupportedException();

        public Task<Result<PromotionCartSnapshot>> GetLatestAsync(
            Guid actorUserId,
            Guid customerId,
            Guid storeId,
            Guid cartId,
            string bearerToken,
            Guid pricingUserId = default,
            bool isVisitorSession = false,
            CancellationToken cancellationToken = default)
        {
            LatestCalls++;
            return Task.FromResult(Result.Success(snapshot));
        }
    }

    private sealed class CapturingEvaluator : IPromotionStatusEvaluator
    {
        public int EvaluateCalls { get; private set; }

        public IReadOnlyList<Guid> LastPromotionIds { get; private set; } = [];

        public PromotionCartSnapshot? LastCart { get; private set; }

        public Task<IReadOnlyList<(Guid PromotionId, Result<MobilePromotionStatusResponse> Result)>> EvaluateManyAsync(
            Guid userId,
            Guid customerId,
            Guid storeId,
            IReadOnlyList<Guid> promotionIds,
            CustomerStorefrontAudience storefront,
            PromotionCartSnapshot? cart,
            CancellationToken cancellationToken)
        {
            EvaluateCalls++;
            LastPromotionIds = promotionIds;
            LastCart = cart;
            IReadOnlyList<(Guid, Result<MobilePromotionStatusResponse>)> rows =
            [
                .. promotionIds.Select(id =>
                (
                    id,
                    Result.Success(new MobilePromotionStatusResponse(
                        id,
                        cart?.CartId,
                        cart?.CartRowVersion,
                        cart?.PricingComplete ?? true,
                        "progress_incomplete",
                        ConditionsMeasurable: false,
                        PurchaseConditionMet: false,
                        Applied: false,
                        AppliedAmountMinorUnits: 0,
                        Description: string.Empty,
                        DiscountType: "percent",
                        DiscountValue: 0m,
                        RequiresCode: false,
                        RequiredPaymentMethodId: null,
                        IsExclusive: false,
                        MinimumPurchaseAmount: 0m,
                        MinimumQuantity: 0,
                        StartsAtUtc: DateTime.UnixEpoch,
                        EndsAtUtc: null,
                        ProgressItems: [],
                        Products: [],
                        CategoryIds: [],
                        Name: "name",
                        Category: "volume",
                        QuantityUnit: "piece"))
                ))
            ];
            return Task.FromResult(rows);
        }
    }

    private sealed class StubCustomerApi(Guid ownedCustomerId, Guid ownedStoreId) : ICustomerStoreAccessApi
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

        Task<CustomerDiscountAudienceLookup> ICustomerStoreAccessApi.GetDiscountAudienceAsync(
            Guid userId,
            Guid customerId,
            Guid? storeId,
            bool delegated,
            CancellationToken cancellationToken) =>
            Task.FromResult(new CustomerDiscountAudienceLookup(false, null));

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
            Task.FromResult(new CustomerStorefrontAudienceLookup(
                CustomerStorefrontAudienceStatus.Accessible,
                new CustomerStorefrontAudience(ownedCustomerId, ownedStoreId, [], [])));
        }
}
