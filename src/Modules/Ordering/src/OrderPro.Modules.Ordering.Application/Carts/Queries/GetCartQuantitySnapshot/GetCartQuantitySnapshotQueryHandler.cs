using OrderPro.Modules.Ordering.Application.Carts.Queries.Persistence;
using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.Ordering.Domain;
using OrderPro.Modules.Ordering.Domain.Carts;
using OrderPro.Modules.Ordering.PublicApi;

namespace OrderPro.Modules.Ordering.Application.Carts.Queries.GetCartQuantitySnapshot;

internal sealed class GetCartQuantitySnapshotQueryHandler(ICartQueryRepository repository)
    : IQueryHandler<GetCartQuantitySnapshotQuery, PromotionCartQuantitySnapshot>
{
    public async Task<Result<PromotionCartQuantitySnapshot>> Handle(
        GetCartQuantitySnapshotQuery request,
        CancellationToken cancellationToken)
    {
        if (request.ActorUserId == Guid.Empty)
        {
            return Result.Failure<PromotionCartQuantitySnapshot>(OrderingErrors.ActorRequired);
        }

        (Guid? foundCartId, PromotionCartQuantityLine[] lines) = await repository.LoadQuantitySnapshotAsync(request, cancellationToken);
        if (request.CartId is Guid requested && requested != Guid.Empty && foundCartId is null)
        {
            return Result.Failure<PromotionCartQuantitySnapshot>(CartErrors.NotFound(requested));
        }

        return new PromotionCartQuantitySnapshot(foundCartId, lines);
    }
}
