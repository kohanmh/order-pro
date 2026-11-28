using OrderPro.Modules.Ordering.Domain.Carts;
using OrderPro.Modules.Ordering.Domain.Carts.CartItems;
using OrderPro.Modules.Ordering.Domain.RoutingOperations;
using OrderPro.BuildingBlocks.Application.Clock;
using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.Modules.Ordering.Application.Abstractions.Data;
using OrderPro.Modules.Ordering.Application.Abstractions.Idempotency;
using OrderPro.Modules.Ordering.Application.Carts.Queries.GetCart;

namespace OrderPro.Modules.Ordering.Application.Carts.Commands.ClearCart;

internal sealed class ClearCartCommandHandler(
    ICartRepository carts,
    IRoutingOperationRepository operations,
    IUnitOfWork unitOfWork,
    IDateTimeProvider dateTimeProvider) : ICommandHandler<ClearCartCommand, CartResponse>
{
    public async Task<Result<CartResponse>> Handle(ClearCartCommand request, CancellationToken cancellationToken)
    {
        var fingerprint = new { request.CartId };
        Result<IdempotencyDecision> evaluated = await CartIdempotency.EvaluateScopedAsync(
            operations,
            request.ActorUserId,
            "clear_cart",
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

        CartItem[] items = cart.Items.ToArray();
        carts.RemoveItems(items);
        foreach (CartItem item in items)
        {
            cart.RemoveItem(item);
        }

        DateTime now = dateTimeProvider.UtcNow;
        Result coupons = cart.SetCoupons([], now);
        if (coupons.IsFailure)
        {
            return Result.Failure<CartResponse>(coupons.Error);
        }

        Result claimed = CartIdempotency.Claim(
            operations,
            request.ActorUserId,
            "clear_cart",
            request.IdempotencyKey,
            fingerprint,
            request.CartId,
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
