using OrderPro.Modules.Ordering.Domain.Carts;
using OrderPro.Modules.Ordering.Domain.Carts.CartItems;
using OrderPro.Modules.Ordering.Domain.RoutingOperations;
using OrderPro.BuildingBlocks.Application.Clock;
using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.Ordering.Application.Abstractions.Catalog;
using OrderPro.Modules.Ordering.Application.Abstractions.Data;
using OrderPro.Modules.Ordering.Application.Abstractions.Idempotency;
using OrderPro.Modules.Ordering.Application.Abstractions.Pricing;
using OrderPro.Modules.Ordering.Application.Carts.Queries.GetCart;

namespace OrderPro.Modules.Ordering.Application.Carts.Commands.RepriceCart;

internal sealed class RepriceCartCommandHandler(
    ICartRepository carts,
    IRoutingOperationRepository operations,
    IPricingQuoteClient pricing,
    ICatalogRuleClient catalogRules,
    IUnitOfWork unitOfWork,
    IDateTimeProvider dateTimeProvider) : ICommandHandler<RepriceCartCommand, CartResponse>
{
    public async Task<Result<CartResponse>> Handle(RepriceCartCommand request, CancellationToken cancellationToken)
    {
        var fingerprint = new { request.CartId, request.VendorBranchId };
        Result<IdempotencyDecision> evaluated = await CartIdempotency.EvaluateScopedAsync(
            operations,
            request.ActorUserId,
            "reprice_cart",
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

        CartItem[] targets = cart.Items
            .Where(item =>
                request.VendorBranchId is not Guid branch
                || branch == Guid.Empty
                || item.VendorBranchId == branch)
            .ToArray();

        foreach (CartItem item in targets)
        {
            Result<VerifiedQuote> quote = await pricing.ResolveAsync(
                item.VendorProductId,
                item.Quantity,
                cart.CustomerId,
                cart.StoreId,
                request.BearerToken,
                cancellationToken);
            if (quote.IsFailure)
            {
                continue;
            }

            Result<CatalogDiscountFacts> facts = await catalogRules.GetAsync(
                quote.Value.ProductId,
                cart.CustomerId,
                cart.StoreId,
                request.BearerToken,
                cancellationToken);
            if (facts.IsFailure)
            {
                continue;
            }

            CartQuoteApplier.Apply(carts, cart, item, quote.Value, facts.Value, item.Quantity);
        }

        DateTime now = dateTimeProvider.UtcNow;
        cart.Touch(now);
        Result claimed = CartIdempotency.Claim(
            operations,
            request.ActorUserId,
            "reprice_cart",
            request.IdempotencyKey,
            fingerprint,
            cart.Id,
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
