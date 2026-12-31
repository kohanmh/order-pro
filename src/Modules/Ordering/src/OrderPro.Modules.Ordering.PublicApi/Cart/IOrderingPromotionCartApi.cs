using OrderPro.BuildingBlocks.Domain;

namespace OrderPro.Modules.Ordering.PublicApi;

public interface IOrderingPromotionCartApi
{
    Task<Result<PromotionCartSnapshot>> GetAsync(
        Guid actorUserId,
        Guid customerId,
        Guid storeId,
        Guid cartId,
        string cartRowVersion,
        string bearerToken,
        Guid pricingUserId = default,
        bool isVisitorSession = false,
        CancellationToken cancellationToken = default);

    Task<Result<PromotionCartSnapshot>> GetLatestAsync(
        Guid actorUserId,
        Guid customerId,
        Guid storeId,
        Guid cartId,
        string bearerToken,
        Guid pricingUserId = default,
        bool isVisitorSession = false,
        CancellationToken cancellationToken = default);

    Task<Result<PromotionCartQuantitySnapshot>> GetQuantitySnapshotAsync(
        Guid actorUserId,
        Guid customerId,
        Guid storeId,
        Guid? cartId,
        CancellationToken cancellationToken = default) =>
        Task.FromResult(Result.Failure<PromotionCartQuantitySnapshot>(
            Error.Problem("Ordering.CartQuantityUnavailable", "Cart quantities are unavailable.")));
}
