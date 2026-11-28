using OrderPro.Modules.Ordering.Domain.Carts;
using OrderPro.Modules.Ordering.Domain.Carts.CartItems;
using OrderPro.Modules.Ordering.Domain.RoutingOperations;
using OrderPro.BuildingBlocks.Application.Clock;
using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.Ordering.Application.Abstractions.Data;
using OrderPro.Modules.Ordering.Application.Abstractions.Idempotency;
using OrderPro.Modules.Ordering.Application.Carts.Queries.GetCart;

namespace OrderPro.Modules.Ordering.Application.Carts.Commands.ClearCartGroup;

internal sealed class ClearCartGroupCommandHandler(
    ICartRepository carts,
    IRoutingOperationRepository operations,
    IUnitOfWork unitOfWork,
    IDateTimeProvider dateTimeProvider) : ICommandHandler<ClearCartGroupCommand, CartResponse>
{
    public async Task<Result<CartResponse>> Handle(
        ClearCartGroupCommand request,
        CancellationToken cancellationToken)
    {
        if (request.VendorBranchId == Guid.Empty)
        {
            return Result.Failure<CartResponse>(CartErrors.VendorBranchRequired);
        }

        var fingerprint = new { request.CartId, request.VendorBranchId };
        Result<IdempotencyDecision> evaluated = await CartIdempotency.EvaluateScopedAsync(
            operations,
            request.ActorUserId,
            "clear_cart_group",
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

        CartItem[] items = cart.Items.Where(x => x.VendorBranchId == request.VendorBranchId).ToArray();
        carts.RemoveItems(items);
        foreach (CartItem item in items)
        {
            cart.RemoveItem(item);
        }

        DateTime now = dateTimeProvider.UtcNow;
        cart.Touch(now);
        Result claimed = CartIdempotency.Claim(
            operations,
            request.ActorUserId,
            "clear_cart_group",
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
