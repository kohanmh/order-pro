using OrderPro.Modules.Ordering.Domain;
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

namespace OrderPro.Modules.Ordering.Application.Carts.Commands.AddProductsToCart;

internal sealed class AddProductsToCartCommandHandler(
    ICartRepository carts,
    IRoutingOperationRepository operations,
    IPricingQuoteClient pricing,
    ICatalogRuleClient catalogRules,
    IInventoryAvailabilityClient inventory,
    IUnitOfWork unitOfWork,
    IDateTimeProvider dateTimeProvider) : ICommandHandler<AddProductsToCartCommand, ReorderResultResponse>
{
    public async Task<Result<ReorderResultResponse>> Handle(
        AddProductsToCartCommand request,
        CancellationToken cancellationToken)
    {
        if (request.CustomerId == Guid.Empty
            || request.StoreId == Guid.Empty
            || request.Lines.Count is 0 or > 500
            || request.Lines.Any(x => x.ProductId == Guid.Empty || x.Quantity <= 0))
        {
            return Result.Failure<ReorderResultResponse>(OrderingErrors.ProductLinesInvalid);
        }

        ProductOfferLine[] canonical = request.Lines
            .GroupBy(x => x.ProductId)
            .Select(x => new ProductOfferLine(x.Key, x.Sum(v => v.Quantity)))
            .OrderBy(x => x.ProductId)
            .ToArray();

        var fingerprint = new { request.CustomerId, request.StoreId, Lines = canonical };
        Result<IdempotencyDecision> evaluated = await CartIdempotency.EvaluateScopedAsync(
            operations,
            request.ActorUserId,
            "add_products_to_cart",
            request.IdempotencyKey,
            fingerprint,
            cancellationToken);

        if (evaluated.IsFailure)
        {
            return Result.Failure<ReorderResultResponse>(evaluated.Error);
        }

        Result<Guid?> replay = CartIdempotency.ReplayOrProceed(evaluated.Value);
        if (replay.IsFailure)
        {
            return Result.Failure<ReorderResultResponse>(replay.Error);
        }

        if (replay.Value.HasValue)
        {
            return new ReorderResultResponse(replay.Value.Value, [], [], true);
        }

        Result<IReadOnlyList<ResolvedProductOffer>> discovered = await pricing.ResolveProductsAsync(
            request.CustomerId,
            request.StoreId,
            canonical,
            request.BearerToken,
            cancellationToken);

        if (discovered.IsFailure)
        {
            return Result.Failure<ReorderResultResponse>(discovered.Error);
        }

        // Peek existing quantities outside the TX so Pricing/Catalog/Inventory HTTP
        // is not held inside Serializable (timeouts there surfaced as HTTP 500).
        Cart? peek = await carts.GetByOwnerScopeAsync(
            request.ActorUserId,
            request.CustomerId,
            request.StoreId,
            cancellationToken);

        Result<PreparedBatch> prepared = await PrepareAsync(
            request,
            discovered.Value,
            peek,
            cancellationToken);
        if (prepared.IsFailure)
        {
            return Result.Failure<ReorderResultResponse>(prepared.Error);
        }

        return await unitOfWork.ExecuteSerializableAsync(
            ct => PersistAsync(request, fingerprint, prepared.Value, ct),
            CartErrors.ConcurrencyConflict,
            CartErrors.Conflict,
            cancellationToken);
    }

    private async Task<Result<PreparedBatch>> PrepareAsync(
        AddProductsToCartCommand request,
        IReadOnlyList<ResolvedProductOffer> discovered,
        Cart? peek,
        CancellationToken cancellationToken)
    {
        var plans = new List<PreparedLine>();
        var skipped = new List<SkippedReorderLineResponse>();

        foreach (ResolvedProductOffer result in discovered)
        {
            if (result.Offer is null)
            {
                skipped.Add(new SkippedReorderLineResponse(result.ProductId, result.SkipReason ?? "offer_unavailable"));
                continue;
            }

            Result<CatalogDiscountFacts> facts = await catalogRules.GetAsync(
                result.ProductId,
                request.CustomerId,
                request.StoreId,
                request.BearerToken,
                cancellationToken);

            if (facts.IsFailure)
            {
                if (CartPricing.IsSkippableOfferError(facts.Error))
                {
                    skipped.Add(new SkippedReorderLineResponse(result.ProductId, facts.Error.Description));
                    continue;
                }

                return Result.Failure<PreparedBatch>(facts.Error);
            }

            Result<int> rounded = CartPricing.RoundToPack(
                Math.Max(result.RequestedQuantity, CartPricing.EffectiveMinimumQuantity(facts.Value, result.Offer)),
                facts.Value.PackSize);

            if (rounded.IsFailure)
            {
                skipped.Add(new SkippedReorderLineResponse(result.ProductId, rounded.Error.Description));
                continue;
            }

            int existingQty = peek?.Items.FirstOrDefault(item =>
                    item.ProductId == result.ProductId
                    && item.VendorBranchId == result.Offer.VendorBranchId)
                ?.Quantity ?? 0;

            int combined;
            try
            {
                combined = checked(existingQty + rounded.Value);
            }
            catch (OverflowException)
            {
                skipped.Add(new SkippedReorderLineResponse(result.ProductId, CartErrors.InvalidQuantity.Description));
                continue;
            }

            Result<VerifiedQuote> quote = await pricing.ResolveAsync(
                result.Offer.VendorProductId,
                combined,
                request.CustomerId,
                request.StoreId,
                request.BearerToken,
                cancellationToken);

            if (quote.IsFailure)
            {
                if (CartPricing.IsSkippableOfferError(quote.Error))
                {
                    skipped.Add(new SkippedReorderLineResponse(result.ProductId, quote.Error.Description));
                    continue;
                }

                return Result.Failure<PreparedBatch>(quote.Error);
            }

            Result quantityCheck = CartPricing.ValidateQuantity(facts.Value, quote.Value, combined);
            if (quantityCheck.IsFailure)
            {
                skipped.Add(new SkippedReorderLineResponse(result.ProductId, quantityCheck.Error.Description));
                continue;
            }

            Result<decimal> available = await inventory.GetAvailableAsync(
                result.ProductId,
                request.StoreId,
                quote.Value.VendorBranchId,
                request.BearerToken,
                cancellationToken);
            Result stock = CartInventory.EnsureAvailable(available, combined);
            if (stock.IsFailure)
            {
                return Result.Failure<PreparedBatch>(stock.Error);
            }

            plans.Add(new PreparedLine(
                result.ProductId,
                rounded.Value,
                existingQty,
                combined,
                facts.Value,
                quote.Value));
        }

        return new PreparedBatch(plans, skipped);
    }

    private async Task<Result<ReorderResultResponse>> PersistAsync(
        AddProductsToCartCommand request,
        object fingerprint,
        PreparedBatch prepared,
        CancellationToken cancellationToken)
    {
        Cart? cart = await carts.GetByOwnerScopeAsync(
            request.ActorUserId,
            request.CustomerId,
            request.StoreId,
            cancellationToken);

        DateTime now = dateTimeProvider.UtcNow;
        if (cart is null)
        {
            Result<Cart> created = Cart.Create(request.ActorUserId, request.CustomerId, request.StoreId, now);
            if (created.IsFailure)
            {
                return Result.Failure<ReorderResultResponse>(created.Error);
            }

            cart = created.Value;
            carts.Insert(cart);
        }
        else
        {
            Cart? tracked = await carts.GetOwnedAsync(request.ActorUserId, cart.Id, cancellationToken);
            cart = tracked ?? cart;
        }

        var added = new List<ReorderLineResponse>();
        var skipped = new List<SkippedReorderLineResponse>(prepared.Skipped);

        foreach (PreparedLine plan in prepared.Plans)
        {
            CartItem? existing = await carts.GetItemByOfferAsync(
                cart.Id,
                plan.ProductId,
                plan.Quote.VendorBranchId,
                cancellationToken);

            int liveExisting = existing?.Quantity ?? 0;
            if (liveExisting != plan.ExpectedExistingQuantity)
            {
                return Result.Failure<ReorderResultResponse>(CartErrors.ConcurrencyConflict);
            }

            Result<CartItem> savedItem = CartQuoteApplier.Apply(
                carts,
                cart,
                existing,
                plan.Quote,
                plan.Facts,
                plan.CombinedQuantity);

            if (savedItem.IsFailure)
            {
                if (CartPricing.IsSkippableOfferError(savedItem.Error))
                {
                    skipped.Add(new SkippedReorderLineResponse(plan.ProductId, savedItem.Error.Description));
                    continue;
                }

                return Result.Failure<ReorderResultResponse>(savedItem.Error);
            }

            added.Add(new ReorderLineResponse(plan.ProductId, plan.AddedQuantity));
        }

        if (added.Count == 0)
        {
            return new ReorderResultResponse(cart.Id, added, skipped, false);
        }

        cart.Touch(now);
        Result claimed = CartIdempotency.Claim(
            operations,
            request.ActorUserId,
            "add_products_to_cart",
            request.IdempotencyKey,
            fingerprint,
            cart.Id,
            now);

        return claimed.IsFailure
            ? Result.Failure<ReorderResultResponse>(claimed.Error)
            : new ReorderResultResponse(cart.Id, added, skipped, false);
    }

    private sealed record PreparedLine(
        Guid ProductId,
        int AddedQuantity,
        int ExpectedExistingQuantity,
        int CombinedQuantity,
        CatalogDiscountFacts Facts,
        VerifiedQuote Quote);

    private sealed record PreparedBatch(
        IReadOnlyList<PreparedLine> Plans,
        IReadOnlyList<SkippedReorderLineResponse> Skipped);
}
