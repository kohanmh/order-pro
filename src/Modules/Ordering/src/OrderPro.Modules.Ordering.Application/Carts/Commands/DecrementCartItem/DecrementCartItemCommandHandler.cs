using OrderPro.BuildingBlocks.Application.Clock;
using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.Ordering.Application.Abstractions.Data;
using OrderPro.Modules.Ordering.Application.Abstractions.Idempotency;
using OrderPro.Modules.Ordering.Domain.Carts;
using OrderPro.Modules.Ordering.Domain.Routing;

namespace OrderPro.Modules.Ordering.Application.Carts.Commands.DecrementCartItem;

internal sealed class DecrementCartItemCommandHandler(
    ICartRepository carts,
    IRoutingOperationRepository operations,
    IUnitOfWork unitOfWork,
    IDateTimeProvider dateTimeProvider) : ICommandHandler<DecrementCartItemCommand, CartResponse>
{
    public async Task<Result<CartResponse>> Handle(
        DecrementCartItemCommand request,
        CancellationToken cancellationToken)
    {
        var fingerprint = new { request.CartId, request.ItemId };
        Result<IdempotencyDecision> evaluated = await CartIdempotency.EvaluateScopedAsync(
            operations,
            request.ActorUserId,
            "remove_one_pack",
            request.IdempotencyKey,
            fingerprint,
            cancellationToken);

        if (evaluated.IsFailure)
        {
            return Result.Failure<CartResponse>(evaluated.Error);
        }

        Result<Guid?> replay = CartIdempotency.ReplayOrProceed(evaluated.Value);
        if (replay.IsFailure)
        {
            return Result.Failure<CartResponse>(replay.Error);
        }

        if (replay.Value.HasValue)
        {
            return await CartResponseFactory.LoadOwnedAsync(
                carts,
                request.ActorUserId,
                request.CartId,
                true,
                cancellationToken);
        }

        Cart? cart = await carts.GetOwnedAsync(request.ActorUserId, request.CartId, cancellationToken);
        if (cart is null)
        {
            return Result.Failure<CartResponse>(CartErrors.NotFound(request.CartId));
        }

        CartItem? item = await carts.GetItemAsync(request.CartId, request.ItemId, cancellationToken);
        if (item is null)
        {
            return Result.Failure<CartResponse>(CartErrors.ItemNotFound);
        }

        Result<bool> decremented = item.DecrementOnePack();
        if (decremented.IsFailure)
        {
            return Result.Failure<CartResponse>(decremented.Error);
        }

        if (!decremented.Value)
        {
            carts.RemoveItem(item);
            cart.RemoveItem(item);
        }

        DateTime now = dateTimeProvider.UtcNow;
        cart.Touch(now);
        Result claimed = CartIdempotency.Claim(
            operations,
            request.ActorUserId,
            "remove_one_pack",
            request.IdempotencyKey,
            fingerprint,
            request.ItemId,
            now);

        if (claimed.IsFailure)
        {
            return Result.Failure<CartResponse>(claimed.Error);
        }

        Result saved = await unitOfWork.SaveAsync(
            CartErrors.ConcurrencyConflict,
            CartErrors.Conflict,
            cancellationToken);

        return saved.IsFailure
            ? Result.Failure<CartResponse>(saved.Error)
            : CartResponseFactory.Create(cart, cart.Items.ToArray(), false);
    }
}
