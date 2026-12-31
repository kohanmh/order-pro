using OrderPro.Modules.Ordering.Application.Carts.Queries.Persistence;
using OrderPro.Modules.Ordering.Domain.Carts;

namespace OrderPro.Modules.Ordering.Application.Carts.Queries.GetCartCount;

internal sealed class GetCartCountQueryHandler(ICartQueryRepository repository)
    : IQueryHandler<GetCartCountQuery, CartCountResponse>
{
    public async Task<Result<CartCountResponse>> Handle(
        GetCartCountQuery request,
        CancellationToken cancellationToken)
    {
        if (request.ActorUserId == Guid.Empty)
        {
            return Result.Failure<CartCountResponse>(OrderingErrors.ActorRequired);
        }

        if (!await repository.IsOwnedAsync(request.CartId, request.ActorUserId, cancellationToken))
        {
            return Result.Failure<CartCountResponse>(CartErrors.NotFound(request.CartId));
        }

        return await repository.CountAsync(request.CartId, cancellationToken);
    }
}
