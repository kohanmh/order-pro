using OrderPro.Modules.Ordering.Domain.Carts;
using OrderPro.Modules.Ordering.Domain.Carts.CartItems;
using OrderPro.Modules.Ordering.Domain.RoutingOperations;
using OrderPro.BuildingBlocks.Application.Clock;
using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.BuildingBlocks.Domain;
using Microsoft.Extensions.Logging;
using OrderPro.Modules.Ordering.Application.Abstractions.Catalog;
using OrderPro.Modules.Ordering.Application.Abstractions.Data;
using OrderPro.Modules.Ordering.Application.Abstractions.Idempotency;
using OrderPro.Modules.Ordering.Application.Abstractions.Inventory;
using OrderPro.Modules.Ordering.Application.Abstractions.Pricing;
using OrderPro.Modules.Ordering.Application.Carts;
using OrderPro.Modules.Ordering.Application.Carts.Queries.GetCart;

namespace OrderPro.Modules.Ordering.Application.Carts.Commands.UpsertCartItem;

internal sealed class UpsertCartItemCommandHandler(
    ICartRepository carts,
    IRoutingOperationRepository operations,
    IPricingQuoteClient pricing,
    ICatalogRuleClient catalogRules,
    IInventoryAvailabilityClient inventory,
    IUnitOfWork unitOfWork,
    IDateTimeProvider dateTimeProvider,
    ILogger<UpsertCartItemCommandHandler> logger) : ICommandHandler<UpsertCartItemCommand, CartResponse>
{
    public async Task<Result<CartResponse>> Handle(UpsertCartItemCommand request, CancellationToken cancellationToken)
    {
        var fingerprint = new
        {
            request.CartId,
            request.VendorProductId,
            request.Quantity,
            request.MutationSource
        };
        Result<IdempotencyDecision> evaluated = await CartIdempotency.EvaluateScopedAsync(
            operations,
            request.ActorUserId,
            "upsert_cart_item",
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

        if (!string.IsNullOrWhiteSpace(request.ExpectedCartRowVersion))
        {
            Result version = RowVersionParser.EnsureMatch(
                cart.RowVersion,
                request.ExpectedCartRowVersion);
            if (version.IsFailure)
            {
                return Result.Failure<CartResponse>(version.Error);
            }
        }

        Result<VerifiedQuote> quote = await pricing.ResolveAsync(
            request.VendorProductId,
            request.Quantity,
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

        Result quantityCheck = CartPricing.ValidateQuantity(facts.Value, quote.Value, request.Quantity);
        if (quantityCheck.IsFailure)
        {
            return Result.Failure<CartResponse>(quantityCheck.Error);
        }

        CartItem? existing = await carts.GetItemByOfferAsync(
            request.CartId,
            quote.Value.ProductId,
            quote.Value.VendorBranchId,
            cancellationToken);

        bool increasing = existing is null || request.Quantity > existing.Quantity;
        if (increasing)
        {
            if (cart.StoreId is not Guid storeId || storeId == Guid.Empty)
            {
                return Result.Failure<CartResponse>(CartErrors.OfferSnapshotIncomplete);
            }

            Result<decimal> available = await inventory.GetAvailableAsync(
                quote.Value.ProductId,
                storeId,
                quote.Value.VendorBranchId,
                request.BearerToken,
                cancellationToken);
            Result stock = CartInventory.EnsureAvailable(available, request.Quantity);
            if (stock.IsFailure)
            {
                return Result.Failure<CartResponse>(stock.Error);
            }
        }

        Result<CartItem> savedItem = CartQuoteApplier.Apply(
            carts,
            cart,
            existing,
            quote.Value,
            facts.Value,
            request.Quantity);

        if (savedItem.IsFailure)
        {
            return Result.Failure<CartResponse>(savedItem.Error);
        }

        DateTime now = dateTimeProvider.UtcNow;
        cart.Touch(now);
        Result claimed = CartIdempotency.Claim(
            operations,
            request.ActorUserId,
            "upsert_cart_item",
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

        if (saved.IsFailure)
        {
            return Result.Failure<CartResponse>(saved.Error);
        }

        if (string.Equals(request.MutationSource, "discount_suggestion", StringComparison.Ordinal)
            && logger.IsEnabled(LogLevel.Information))
        {
            logger.LogInformation(
                "Applied discount suggestion for cart {CartId}, product {ProductId}, vendor product {VendorProductId}, target quantity {TargetQuantity}",
                cart.Id,
                quote.Value.ProductId,
                quote.Value.VendorProductId,
                request.Quantity);
        }

        return CartResponseFactory.Create(cart, cart.Items.ToArray(), false);
    }
}
