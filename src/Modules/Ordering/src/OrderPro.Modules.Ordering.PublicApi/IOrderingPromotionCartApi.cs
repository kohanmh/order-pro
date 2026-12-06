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
        CancellationToken cancellationToken = default);

    Task<Result<PromotionCartSnapshot>> GetLatestAsync(
        Guid actorUserId,
        Guid customerId,
        Guid storeId,
        Guid cartId,
        string bearerToken,
        CancellationToken cancellationToken = default);
}
