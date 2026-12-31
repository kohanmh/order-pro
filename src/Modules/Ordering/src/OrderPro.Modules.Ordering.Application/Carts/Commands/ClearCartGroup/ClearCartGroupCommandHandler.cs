using OrderPro.BuildingBlocks.Application.Idempotency;
using OrderPro.Modules.Ordering.Domain.Carts;
using OrderPro.Modules.Ordering.Domain.Carts.CartItems;
using OrderPro.Modules.Ordering.Application.Abstractions.Data;
using OrderPro.Modules.Ordering.Application.Abstractions.Idempotency;
using OrderPro.Modules.Ordering.Application.Carts.Queries.GetCart;

namespace OrderPro.Modules.Ordering.Application.Carts.Commands.ClearCartGroup;

internal sealed class ClearCartGroupCommandHandler(
    ICartCommandRepository carts,
    IBusinessIdempotency<OrderingWriteModule> operations,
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
        Result<EvaluatedIdempotency> evaluated = await CartIdempotency.EvaluateSharedAsync(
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

        if (evaluated.Value.ShouldReplay)
        {
            return await ReplayAsync(evaluated.Value.ResourceId, cancellationToken);
        }

        return await OrderingIdempotency.ExecuteResourceAsync(
            operations, evaluated.Value, unitOfWork,
            async (claim, ct) =>
            {
                Cart? cart = await carts.GetOwnedAsync(request.ActorUserId, request.CartId, ct);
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
                claim(request.CartId);

                Result saved = await unitOfWork.SaveAsync(
                    CartErrors.ConcurrencyConflict,
                    CartErrors.Conflict,
                    ct);

                return saved.IsFailure
                    ? Result.Failure<CartResponse>(saved.Error)
                    : CartResponseFactory.Create(cart, cart.Items.ToArray(), false);
            }, ReplayAsync, CartErrors.ConcurrencyConflict, CartErrors.Conflict, cancellationToken);

        Task<Result<CartResponse>> ReplayAsync(Guid replayId, CancellationToken ct) =>
            CartResponseFactory.LoadOwnedAsync(
                carts,
                request.ActorUserId,
                request.CartId,
                true,
                ct);
    }
}
