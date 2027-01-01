using Microsoft.Extensions.Logging;
using OrderPro.Modules.Catalog.PublicApi;
using OrderPro.Modules.Customers.PublicApi;
using OrderPro.Modules.Engagement.PublicApi;
using OrderPro.BuildingBlocks.Application.Idempotency;
using OrderPro.Modules.Ordering.Domain.Carts;
using OrderPro.Modules.Ordering.Application.Abstractions.Data;
using OrderPro.Modules.Ordering.Application.Abstractions.Idempotency;
using OrderPro.Modules.Ordering.Application.Carts.Queries.GetCart;
using OrderPro.Modules.Ordering.Domain.RoutingOperations;
using OrderPro.Modules.Pricing.PublicApi;

namespace OrderPro.Modules.Ordering.Application.Carts.Commands.SetCartCoupons;

internal sealed class SetCartCouponsCommandHandler(
    ICartCommandRepository carts,
    IBusinessIdempotency<OrderingWriteModule> operations,
    ICatalogQueryApi catalog, IPricingQueryApi pricing, ICustomerStoreAccessApi customers, IEngagementPricingApi engagement,
    IUnitOfWork unitOfWork,
    IDateTimeProvider dateTimeProvider,
    ILogger<SetCartCouponsCommandHandler> logger) : ICommandHandler<SetCartCouponsCommand, CartResponse>
{
    public async Task<Result<CartResponse>> Handle(SetCartCouponsCommand request, CancellationToken cancellationToken)
    {
        string[] codes = request.CouponCodes
            .Select(x => x.Trim().ToUpperInvariant())
            .Order(StringComparer.Ordinal)
            .ToArray();

        var fingerprint = new { request.CartId, Codes = codes };
        Result<EvaluatedIdempotency> evaluated = await CartIdempotency.EvaluateSharedAsync(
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

                claim(request.CartId);

                Result saved = await unitOfWork.SaveAsync(
                    CartErrors.ConcurrencyConflict,
                    CartErrors.Conflict,
                    ct);

                return saved.IsFailure
                    ? Result.Failure<CartResponse>(saved.Error)
                    : await CartPricedResponse.BuildAsync(cart, false, catalog, pricing, customers, engagement, request.ActorUserId, request.BearerToken, ct, logger);
            }, ReplayAsync, CartErrors.ConcurrencyConflict, CartErrors.Conflict, cancellationToken);

        async Task<Result<CartResponse>> ReplayAsync(Guid replayId, CancellationToken ct)
        {
            Cart? replayCart = await carts.GetOwnedAsync(request.ActorUserId, request.CartId, ct);
            if (replayCart is null)
            {
                return Result.Failure<CartResponse>(CartErrors.NotFound(request.CartId));
            }
            return await CartPricedResponse.BuildAsync(replayCart, true, catalog, pricing, customers, engagement,
                request.ActorUserId, request.BearerToken, ct, logger);
        }
    }
}