using OrderPro.BuildingBlocks.Application.Idempotency;
using OrderPro.Modules.Catalog.PublicApi;
using OrderPro.Modules.Ordering.Domain.Carts;
using OrderPro.Modules.Ordering.Domain.Carts.CartItems;
using OrderPro.Modules.Ordering.Application.Abstractions.Catalog;
using OrderPro.Modules.Ordering.Application.Abstractions.Data;
using OrderPro.Modules.Ordering.Application.Abstractions.Idempotency;
using OrderPro.Modules.Ordering.Application.Abstractions.Pricing;
using OrderPro.Modules.Ordering.Application.Carts.Queries.GetCart;
using OrderPro.Modules.Inventory.PublicApi;
using OrderPro.Modules.Pricing.PublicApi;

namespace OrderPro.Modules.Ordering.Application.Carts.Commands.AddCartItem;

internal sealed class AddCartItemCommandHandler(
    ICartCommandRepository carts,
    IBusinessIdempotency<OrderingWriteModule> operations,
    IPricingOfferApi pricing,
    ICatalogQueryApi catalog,
    IInventoryAvailabilityApi inventory,
    IUnitOfWork unitOfWork,
    IDateTimeProvider dateTimeProvider) : ICommandHandler<AddCartItemCommand, CartResponse>
{
    public async Task<Result<CartResponse>> Handle(AddCartItemCommand request, CancellationToken cancellationToken)
    {
        var fingerprint = new { request.CartId, request.ProductId, request.Quantity };
        Result<EvaluatedIdempotency> evaluated = await CartIdempotency.EvaluateSharedAsync(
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

        var replay = Result.Success<Guid?>(evaluated.Value.ShouldReplay ? evaluated.Value.ResourceId : null);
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

        Result<IReadOnlyList<PricingResolvedProductOffer>> discovered = await pricing.ResolveProductOffersAsync(
            cart.CustomerId,
            storeId,
            [new PricingProductOfferLine(request.ProductId, request.Quantity)],
            request.BearerToken,
            request.PricingUserId,
            request.IsVisitorSession,
            cancellationToken);

        if (discovered.IsFailure)
        {
            return Result.Failure<CartResponse>(discovered.Error);
        }

        // Pricing / Catalog / Inventory HTTP must stay outside Serializable
        // (timeouts inside the TX previously surfaced as HTTP 500).
        CartItem? peekItem = null;
        PricingResolvedProductOffer? resolved = discovered.Value.FirstOrDefault(x => x.ProductId == request.ProductId);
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
            ct => OrderingIdempotency.ExecuteWithinTransactionAsync(operations, IdempotencyDecision.Proceed() with { Definition = evaluated.Value.Definition },
                (claim, token) => PersistAsync(request, claim, prepared.Value, token), (replayId, token) => CartResponseFactory.LoadOwnedAsync(carts, request.ActorUserId, request.CartId, true, token), ct),
            CartErrors.ConcurrencyConflict,
            CartErrors.Conflict,
            cancellationToken);
    }

    private async Task<Result<PreparedAdd>> PrepareAsync(
        AddCartItemCommand request,
        Cart cart,
        Guid storeId,
        IReadOnlyList<PricingResolvedProductOffer> discovered,
        CartItem? peekItem,
        CancellationToken cancellationToken)
    {
        PricingResolvedProductOffer? result = discovered.FirstOrDefault(x => x.ProductId == request.ProductId);
        if (result is null || result.Offer is null)
        {
            return Result.Failure<PreparedAdd>(CartErrors.OfferUnavailable);
        }

        Result<CatalogProductDiscountFacts> catalogFacts = await catalog.GetProductDiscountFactsAsync(
            result.ProductId,
            cart.CustomerId,
            storeId,
            request.ActorUserId,
            cancellationToken);

        if (catalogFacts.IsFailure)
        {
            return Result.Failure<PreparedAdd>(catalogFacts.Error);
        }

        CatalogDiscountFacts facts = Map(catalogFacts.Value);
        VerifiedQuote discoveredOffer = Map(result.Offer);
        int existingQty = peekItem?.Quantity ?? 0;
        Result<int> combinedResult = CartPricing.CombineAddedQuantity(
            existingQty,
            result.RequestedQuantity,
            facts,
            discoveredOffer);
        if (combinedResult.IsFailure)
        {
            return Result.Failure<PreparedAdd>(combinedResult.Error);
        }

        int combined = combinedResult.Value;

        Result<PricingVerifiedOffer> resolvedQuote = await pricing.ResolveVerifiedOfferAsync(
            result.Offer.VendorProductId,
            combined,
            cart.CustomerId,
            storeId,
            request.BearerToken,
            request.PricingUserId,
            request.IsVisitorSession,
            cancellationToken);

        if (resolvedQuote.IsFailure)
        {
            return Result.Failure<PreparedAdd>(resolvedQuote.Error);
        }

        VerifiedQuote quote = Map(resolvedQuote.Value);
        if (quote.VendorProductId != discoveredOffer.VendorProductId
            || quote.VendorBranchId != discoveredOffer.VendorBranchId
            || quote.VendorId != discoveredOffer.VendorId)
        {
            return Result.Failure<PreparedAdd>(CartErrors.OfferUnavailable);
        }

        Result quantityCheck = CartPricing.ValidateQuantity(facts, quote, combined);
        if (quantityCheck.IsFailure)
        {
            return Result.Failure<PreparedAdd>(quantityCheck.Error);
        }

        Result<decimal> available = await inventory.GetAvailableQuantityAsync(
            result.ProductId,
            storeId,
            quote.VendorBranchId,
            cancellationToken);
        Result stock = CartInventory.EnsureAvailable(available, combined);
        if (stock.IsFailure)
        {
            return Result.Failure<PreparedAdd>(stock.Error);
        }

        return new PreparedAdd(
            result.ProductId,
            quote.VendorBranchId,
            existingQty,
            combined,
            facts,
            quote);
    }

    private async Task<Result<CartResponse>> PersistAsync(
        AddCartItemCommand request,
        Action<Guid> claim,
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
        claim(savedItem.Value.Id);
        return CartResponseFactory.Create(cart, cart.Items.ToArray(), false);
    }

    private static CatalogDiscountFacts Map(CatalogProductDiscountFacts facts) =>
        new(
            facts.ProductId,
            facts.ProductName,
            facts.ProductSku,
            facts.Unit,
            facts.MinOrderQuantity,
            facts.MaxOrderQuantity,
            facts.PackSize,
            facts.PiecesPerCarton,
            facts.TaxPercent,
            facts.CategoryIds,
            facts.AllowedPaymentMethodIds,
            facts.AllowedDeliveryMethodIds);

    private static VerifiedQuote Map(PricingVerifiedOffer quote) =>
        new(
            quote.VendorProductId,
            quote.ProductId,
            quote.VendorId,
            quote.VendorBranchId,
            quote.PriceId,
            quote.SellPrice,
            quote.UnitCost,
            quote.PricingSource,
            quote.PricingReference,
            quote.VendorName,
            quote.Currency,
            quote.PricedAtUtc,
            quote.ValidFromUtc,
            quote.ValidUntilUtc,
            quote.OfferMinimumQuantity,
            quote.SupportedPaymentMethodIds,
            quote.SupportedDeliveryMethodIds);

    private sealed record PreparedAdd(
        Guid ProductId,
        Guid VendorBranchId,
        int ExpectedExistingQuantity,
        int CombinedQuantity,
        CatalogDiscountFacts Facts,
        VerifiedQuote Quote);
}
