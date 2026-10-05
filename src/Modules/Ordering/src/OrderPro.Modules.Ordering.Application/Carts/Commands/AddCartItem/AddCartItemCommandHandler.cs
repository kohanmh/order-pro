using OrderPro.BuildingBlocks.Application.Clock;
using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.Ordering.Application.Abstractions.Catalog;
using OrderPro.Modules.Ordering.Application.Abstractions.Data;
using OrderPro.Modules.Ordering.Application.Abstractions.Idempotency;
using OrderPro.Modules.Ordering.Application.Abstractions.Inventory;
using OrderPro.Modules.Ordering.Application.Abstractions.Pricing;
using OrderPro.Modules.Ordering.Domain.Carts;
using OrderPro.Modules.Ordering.Domain.Routing;

namespace OrderPro.Modules.Ordering.Application.Carts.Commands.AddCartItem;

internal sealed class AddCartItemCommandHandler(
    ICartRepository carts,
    IRoutingOperationRepository operations,
    IPricingQuoteClient pricing,
    ICatalogRuleClient catalogRules,
    IInventoryAvailabilityClient inventory,
    IUnitOfWork unitOfWork,
    IDateTimeProvider dateTimeProvider) : ICommandHandler<AddCartItemCommand, CartResponse>
{
    public async Task<Result<CartResponse>> Handle(AddCartItemCommand request, CancellationToken cancellationToken)
    {
        var fingerprint = new { request.CartId, request.VendorProductId, request.Quantity };
        Result<IdempotencyDecision> evaluated = await CartIdempotency.EvaluateScopedAsync(
            operations,
            request.ActorUserId,
            "add_cart_item",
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

        CartItem? existing = await carts.GetItemByVendorProductAsync(
            request.CartId,
            request.VendorProductId,
            cancellationToken);

        int quantity;
        try
        {
            quantity = checked((existing?.Quantity ?? 0) + request.Quantity);
        }
        catch (OverflowException)
        {
            return Result.Failure<CartResponse>(CartErrors.InvalidQuantity);
        }

        Result<VerifiedQuote> quote = await pricing.ResolveAsync(
            request.VendorProductId,
            quantity,
            cart.CustomerId,
            cart.StoreId,
            request.BearerToken,
            cancellationToken);

        if (quote.IsFailure)
        {
            return Result.Failure<CartResponse>(quote.Error);
        }

        Result<CatalogDiscountFacts> facts = await catalogRules.GetAsync(
            quote.Value.ProductId,
            cart.CustomerId,
            cart.StoreId,
            request.BearerToken,
            cancellationToken);

        if (facts.IsFailure)
        {
            return Result.Failure<CartResponse>(facts.Error);
        }

        Result quantityCheck = CartPricing.ValidateQuantity(facts.Value, quote.Value, quantity);
        if (quantityCheck.IsFailure)
        {
            return Result.Failure<CartResponse>(quantityCheck.Error);
        }

        if (cart.StoreId is not Guid storeId || storeId == Guid.Empty)
        {
            return Result.Failure<CartResponse>(CartErrors.OutOfStock);
        }

        Result<decimal> available = await inventory.GetAvailableAsync(
            quote.Value.ProductId,
            storeId,
            quote.Value.VendorBranchId,
            request.BearerToken,
            cancellationToken);
        if (available.IsFailure || available.Value < quantity)
        {
            return Result.Failure<CartResponse>(CartErrors.OutOfStock);
        }

        Result<CartItem> savedItem = CartQuoteApplier.Apply(
            carts,
            cart,
            existing,
            quote.Value,
            facts.Value,
            quantity);

        if (savedItem.IsFailure)
        {
            return Result.Failure<CartResponse>(savedItem.Error);
        }

        DateTime now = dateTimeProvider.UtcNow;
        cart.Touch(now);
        Result claimed = CartIdempotency.Claim(
            operations,
            request.ActorUserId,
            "add_cart_item",
            request.IdempotencyKey,
            fingerprint,
            savedItem.Value.Id,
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
