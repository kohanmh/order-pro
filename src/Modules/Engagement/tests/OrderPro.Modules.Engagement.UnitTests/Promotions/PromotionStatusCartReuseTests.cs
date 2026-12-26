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
        var sender = new CapturingSender();

        var handler = new GetMobilePromotionStatusesQueryHandler(sender, customers, cartApi);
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
        Assert.Equal(3, sender.StatusCalls);
        Assert.All(sender.PreloadedCartFlags, flag => Assert.True(flag));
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

    private sealed class CapturingSender : MediatR.ISender
    {
        public int StatusCalls { get; private set; }
        public List<bool> PreloadedCartFlags { get; } = [];

        public Task<TResponse> Send<TResponse>(
            MediatR.IRequest<TResponse> request,
            CancellationToken cancellationToken = default)
        {
            if (request is GetMobilePromotionStatusQuery status)
            {
                StatusCalls++;
                PreloadedCartFlags.Add(status.PreloadedCart is not null);
                var response = new MobilePromotionStatusResponse(
                    status.PromotionId,
                    status.CartId,
                    status.PreloadedCart?.CartRowVersion,
                    status.PreloadedCart?.PricingComplete ?? true,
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
                    QuantityUnit: "piece");
                return Task.FromResult((TResponse)(object)Result.Success(response));
            }

            throw new NotSupportedException(request.GetType().FullName);
        }

        public Task Send<TRequest>(TRequest request, CancellationToken cancellationToken = default)
            where TRequest : MediatR.IRequest =>
            throw new NotSupportedException();

        public Task<object?> Send(object request, CancellationToken cancellationToken = default) =>
            throw new NotSupportedException();

        public IAsyncEnumerable<TResponse> CreateStream<TResponse>(
            MediatR.IStreamRequest<TResponse> request,
            CancellationToken cancellationToken = default) =>
            throw new NotSupportedException();

        public IAsyncEnumerable<object?> CreateStream(
            object request,
            CancellationToken cancellationToken = default) =>
            throw new NotSupportedException();
    }
}
