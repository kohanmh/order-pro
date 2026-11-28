using OrderPro.Modules.Ordering.Domain.Carts;
using OrderPro.Modules.Ordering.Domain.Carts.CartItems;
using OrderPro.Modules.Ordering.Domain.RoutingOperations;
using OrderPro.BuildingBlocks.Application.Clock;
using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.Ordering.Application.Abstractions.Catalog;
using OrderPro.Modules.Ordering.Application.Abstractions.Data;
using OrderPro.Modules.Ordering.Application.Abstractions.Idempotency;
using OrderPro.Modules.Ordering.Application.Abstractions.Inventory;
using OrderPro.Modules.Ordering.Application.Abstractions.Pricing;
using OrderPro.Modules.Ordering.Application.Carts;
using OrderPro.Modules.Ordering.Application.Carts.Queries.GetCart;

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
        var fingerprint = new { request.CartId, request.ProductId, request.Quantity };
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

        if (cart.StoreId is not Guid storeId || storeId == Guid.Empty)
        {
            return Result.Failure<CartResponse>(CartErrors.OfferSnapshotIncomplete);
        }

        Result<IReadOnlyList<ResolvedProductOffer>> discovered = await pricing.ResolveProductsAsync(
            cart.CustomerId,
            storeId,
            [new ProductOfferLine(request.ProductId, request.Quantity)],
            request.BearerToken,
            cancellationToken);

        if (discovered.IsFailure)
        {
            return Result.Failure<CartResponse>(discovered.Error);
        }

        // Pricing / Catalog / Inventory HTTP must stay outside Serializable
        // (timeouts inside the TX previously surfaced as HTTP 500).
        CartItem? peekItem = null;
        ResolvedProductOffer? resolved = discovered.Value.FirstOrDefault(x => x.ProductId == request.ProductId);
        if (resolved?.Offer is not null)
        {
            peekItem = await carts.GetItemByOfferAsync(
                cart.Id,
                resolved.ProductId,
                resolved.Offer.VendorBranchId,
                cancellationToken);
        }

        Result<PreparedAdd> prepared = await PrepareAsync(
            request,
            cart,
            storeId,
            discovered.Value,
            peekItem,
            cancellationToken);
        if (prepared.IsFailure)
        {
            return Result.Failure<CartResponse>(prepared.Error);
        }

        return await unitOfWork.ExecuteSerializableAsync(
            ct => PersistAsync(request, fingerprint, prepared.Value, ct),
            CartErrors.ConcurrencyConflict,
            CartErrors.Conflict,
            cancellationToken);
    }

    private async Task<Result<PreparedAdd>> PrepareAsync(
        AddCartItemCommand request,
        Cart cart,
        Guid storeId,
        IReadOnlyList<ResolvedProductOffer> discovered,
        CartItem? peekItem,
        CancellationToken cancellationToken)
    {
        ResolvedProductOffer? result = discovered.FirstOrDefault(x => x.ProductId == request.ProductId);
        if (result is null || result.Offer is null)
        {
            return Result.Failure<PreparedAdd>(CartErrors.OfferUnavailable);
        }

        Result<CatalogDiscountFacts> facts = await catalogRules.GetAsync(
            result.ProductId,
            cart.CustomerId,
            storeId,
            request.BearerToken,
            cancellationToken);

        if (facts.IsFailure)
        {
            return Result.Failure<PreparedAdd>(facts.Error);
        }

        Result<int> rounded = CartPricing.RoundToPack(
            Math.Max(result.RequestedQuantity, CartPricing.EffectiveMinimumQuantity(facts.Value, result.Offer)),
            facts.Value.PackSize);

        if (rounded.IsFailure)
        {
            return Result.Failure<PreparedAdd>(rounded.Error);
        }

        int existingQty = peekItem?.Quantity ?? 0;
        int combined;
        try
        {
            combined = checked(existingQty + rounded.Value);
        }
        catch (OverflowException)
        {
            return Result.Failure<PreparedAdd>(CartErrors.InvalidQuantity);
        }

        Result<VerifiedQuote> quote = await pricing.ResolveAsync(
            result.Offer.VendorProductId,
            combined,
            cart.CustomerId,
            storeId,
            request.BearerToken,
            cancellationToken);

        if (quote.IsFailure)
        {
            return Result.Failure<PreparedAdd>(quote.Error);
        }

        Result quantityCheck = CartPricing.ValidateQuantity(facts.Value, quote.Value, combined);
        if (quantityCheck.IsFailure)
        {
            return Result.Failure<PreparedAdd>(quantityCheck.Error);
        }

        Result<decimal> available = await inventory.GetAvailableAsync(
            result.ProductId,
            storeId,
            quote.Value.VendorBranchId,
            request.BearerToken,
            cancellationToken);
        Result stock = CartInventory.EnsureAvailable(available, combined);
        if (stock.IsFailure)
        {
            return Result.Failure<PreparedAdd>(stock.Error);
        }

        return new PreparedAdd(
            result.ProductId,
            quote.Value.VendorBranchId,
            existingQty,
            combined,
            facts.Value,
            quote.Value);
    }

    private async Task<Result<CartResponse>> PersistAsync(
        AddCartItemCommand request,
        object fingerprint,
        PreparedAdd prepared,
        CancellationToken cancellationToken)
    {
        Cart? cart = await carts.GetOwnedAsync(request.ActorUserId, request.CartId, cancellationToken);
        if (cart is null)
        {
            return Result.Failure<CartResponse>(CartErrors.NotFound(request.CartId));
        }

        CartItem? existing = await carts.GetItemByOfferAsync(
            cart.Id,
            prepared.ProductId,
            prepared.VendorBranchId,
            cancellationToken);

        int liveExisting = existing?.Quantity ?? 0;
        if (liveExisting != prepared.ExpectedExistingQuantity)
        {
            return Result.Failure<CartResponse>(CartErrors.ConcurrencyConflict);
        }

        Result<CartItem> savedItem = CartQuoteApplier.Apply(
            carts,
            cart,
            existing,
            prepared.Quote,
            prepared.Facts,
            prepared.CombinedQuantity);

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

        return claimed.IsFailure
            ? Result.Failure<CartResponse>(claimed.Error)
            : CartResponseFactory.Create(cart, cart.Items.ToArray(), false);
    }

    private sealed record PreparedAdd(
        Guid ProductId,
        Guid VendorBranchId,
        int ExpectedExistingQuantity,
        int CombinedQuantity,
        CatalogDiscountFacts Facts,
        VerifiedQuote Quote);
}
