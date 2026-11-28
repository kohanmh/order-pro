using OrderPro.Modules.Ordering.Domain.Carts;
using OrderPro.Modules.Ordering.Domain.Orders;
using OrderPro.Modules.Ordering.Domain.RoutingOperations;
using OrderPro.BuildingBlocks.Application.Clock;
using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.Ordering.Application.Abstractions.Data;
using OrderPro.Modules.Ordering.Application.Abstractions.Idempotency;
using OrderPro.Modules.Ordering.Application.Carts.Queries.GetCart;

namespace OrderPro.Modules.Ordering.Application.Carts.Commands.SetCartCoupons;

internal sealed class SetCartCouponsCommandHandler(
    ICartRepository carts,
    IRoutingOperationRepository operations,
    IUnitOfWork unitOfWork,
    IDateTimeProvider dateTimeProvider) : ICommandHandler<SetCartCouponsCommand, CartResponse>
{
    public async Task<Result<CartResponse>> Handle(SetCartCouponsCommand request, CancellationToken cancellationToken)
    {
        string[] codes = request.CouponCodes
            .Select(x => x.Trim().ToUpperInvariant())
            .Order(StringComparer.Ordinal)
            .ToArray();

        var fingerprint = new { request.CartId, Codes = codes };
        Result<IdempotencyDecision> evaluated = await CartIdempotency.EvaluateScopedAsync(
            operations,
            request.ActorUserId,
            "cart_coupons",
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

        Result version = RowVersionParser.EnsureMatch(cart.RowVersion, request.RowVersion);
        if (version.IsFailure)
        {
            return Result.Failure<CartResponse>(version.Error);
        }

        DateTime now = dateTimeProvider.UtcNow;
        Result coupons = cart.SetCoupons(codes, now);
        if (coupons.IsFailure)
        {
            return Result.Failure<CartResponse>(coupons.Error);
        }

        Result claimed = CartIdempotency.Claim(
            operations,
            request.ActorUserId,
            "cart_coupons",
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
