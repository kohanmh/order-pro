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
using OrderPro.Modules.Ordering.Application.Abstractions.Pricing;
using OrderPro.Modules.Ordering.Application.Abstractions.Customers;
using OrderPro.Modules.Ordering.Application.Abstractions.Engagement;
using OrderPro.Modules.Ordering.Application.Carts.Queries.GetCart;
using CartLookupItem = OrderPro.Modules.Ordering.Application.Abstractions.Catalog.CatalogProductLookupItem;
using OrderPro.Modules.Catalog.PublicApi;
using OrderPro.Modules.Inventory.PublicApi;
using OrderPro.Modules.Pricing.PublicApi;

namespace OrderPro.Modules.Ordering.Application.Carts.Commands.AddProductsToCart;

internal sealed class AddProductsToCartCommandHandler(
    ICartRepository carts,
    IRoutingOperationRepository operations,
    IPricingApi pricing,
    ICatalogApi catalog,
    IInventoryApi inventory,
    IUnitOfWork unitOfWork,
    IDateTimeProvider dateTimeProvider,
    ICatalogProductLookupClient? productLookups = null,
    IVendorBranchLookupClient? branchLookups = null,
    ICatalogRuleClient? catalogRules = null,
    ICustomerRuleClient? customerRules = null,
    IEngagementDiscountClient? discounts = null) : ICommandHandler<AddProductsToCartCommand, ReorderResultResponse>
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

        PricingProductOfferLine[] canonical = request.Lines
            .GroupBy(x => x.ProductId)
            .Select(x => new PricingProductOfferLine(x.Key, x.Sum(v => v.Quantity)))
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
            return await AttachCartAsync(
                new ReorderResultResponse(replay.Value.Value, [], [], true),
                request,
                null,
                cancellationToken);
        }

        Result<IReadOnlyList<PricingResolvedProductOffer>> discovered = await pricing.ResolveProductOffersAsync(
            request.CustomerId,
            request.StoreId,
            canonical,
            request.BearerToken,
            cancellationToken);

        if (discovered.IsFailure)
        {
            return Result.Failure<ReorderResultResponse>(OrderingErrors.ProductOfferResolutionFailed);
        }

        // Resolve cross-module data before entering the serializable transaction.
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

        Result<ReorderResultResponse> committed = await unitOfWork.ExecuteSerializableAsync(
            ct => PersistAsync(request, fingerprint, prepared.Value, ct),
            CartErrors.ConcurrencyConflict,
            CartErrors.Conflict,
            cancellationToken);
        return committed.IsFailure || committed.Value.Added.Count == 0
            ? committed
            : await AttachCartAsync(committed.Value, request, prepared.Value, cancellationToken);
    }

    private async Task<ReorderResultResponse> AttachCartAsync(
        ReorderResultResponse result,
        AddProductsToCartCommand request,
        PreparedBatch? prepared,
        CancellationToken cancellationToken)
    {
        if (productLookups is null || branchLookups is null
            || catalogRules is null || customerRules is null || discounts is null)
        {
            return result;
        }

        try
        {
            Cart? cart = await carts.GetOwnedAsync(request.ActorUserId, result.CartId, cancellationToken);
            if (cart is null)
            {
                return result;
            }

            IReadOnlyList<CartItem> items = cart.Items.Count > 0
                ? cart.Items.ToArray()
                : await carts.ListItemsAsync(cart.Id, cancellationToken);
            Dictionary<Guid, CatalogDiscountFacts> knownFacts = prepared?.Plans
                .GroupBy(plan => plan.ProductId)
                .ToDictionary(group => group.Key, group => group.First().Facts)
                ?? new Dictionary<Guid, CatalogDiscountFacts>();
            IReadOnlyDictionary<Guid, CartLookupItem> products = await LoadDisplayProductsAsync(
                productLookups,
                items.Select(item => item.ProductId).ToArray(),
                knownFacts,
                request.BearerToken,
                cancellationToken);

            Guid[] branchIds = [.. items.Select(item => item.VendorBranchId ?? Guid.Empty)
                .Where(id => id != Guid.Empty).Distinct()];
            IReadOnlyDictionary<Guid, VendorBranchLookupItem> branches = branchIds.Length == 0
                ? new Dictionary<Guid, VendorBranchLookupItem>()
                : await branchLookups.GetByIdsAsync(branchIds, request.BearerToken, cancellationToken);
            CartResponse snapshot = CartResponseFactory.Create(cart, items, result.Replayed, products, branches);
            CartResponse priced = await CartDisplayPriceApplier.ApplyCartAsync(
                snapshot,
                catalogRules,
                customerRules,
                discounts,
                request.BearerToken,
                cancellationToken,
                knownFacts);
            return result with { Cart = priced };
        }
        catch (Exception exception) when (exception is not OperationCanceledException)
        {
            // The cart has already committed. The client can reload the cart
            // when an optional display dependency fails.
            return result;
        }
    }

    internal static async Task<IReadOnlyDictionary<Guid, CartLookupItem>> LoadDisplayProductsAsync(
        ICatalogProductLookupClient productLookups,
        IReadOnlyList<Guid> itemProductIds,
        IReadOnlyDictionary<Guid, CatalogDiscountFacts> knownFacts,
        string bearerToken,
        CancellationToken cancellationToken)
    {
        Guid[] productIds = [.. itemProductIds.Where(id => id != Guid.Empty).Distinct()];
        IReadOnlyDictionary<Guid, CartLookupItem> fetchedProducts = productIds.Length == 0
            ? new Dictionary<Guid, CartLookupItem>()
            : await productLookups.GetByIdsAsync(productIds, bearerToken, cancellationToken);
        var products = fetchedProducts.ToDictionary(pair => pair.Key, pair => pair.Value);
        foreach ((Guid id, CatalogDiscountFacts facts) in knownFacts)
        {
            if (!products.ContainsKey(id))
            {
                products[id] = new CartLookupItem(
                    id, facts.ProductName, facts.ProductSku, facts.Unit, facts.Unit);
            }
        }

        return products;
    }

    private async Task<Result<PreparedBatch>> PrepareAsync(
        AddProductsToCartCommand request,
        IReadOnlyList<PricingResolvedProductOffer> discovered,
        Cart? peek,
        CancellationToken cancellationToken)
    {
        var plans = new List<PreparedLine>();
        var skipped = new List<SkippedReorderLineResponse>();

        foreach (PricingResolvedProductOffer result in discovered)
        {
            if (result.Offer is null)
            {
                skipped.Add(new SkippedReorderLineResponse(result.ProductId, result.SkipReason ?? "offer_unavailable"));
                continue;
            }

            Result<CatalogProductDiscountFacts> catalogFacts = await catalog.GetProductDiscountFactsAsync(
                result.ProductId,
                request.CustomerId,
                request.StoreId,
                request.ActorUserId,
                cancellationToken);

            if (catalogFacts.IsFailure)
            {
                skipped.Add(new SkippedReorderLineResponse(
                    result.ProductId,
                    OrderingErrors.CatalogFactsFailed.Description));
                continue;
            }

            CatalogDiscountFacts facts = Map(catalogFacts.Value);
            VerifiedQuote discoveredOffer = Map(result.Offer);

            int existingQty = peek?.Items.FirstOrDefault(item =>
                    item.ProductId == result.ProductId
                    && item.VendorBranchId == result.Offer.VendorBranchId)
                ?.Quantity ?? 0;

            Result<int> rounded = CartPricing.RoundToPack(
                Math.Max(result.RequestedQuantity,
                    existingQty > 0 ? 1 : CartPricing.EffectiveMinimumQuantity(facts, discoveredOffer)),
                facts.PackSize);

            if (rounded.IsFailure)
            {
                skipped.Add(new SkippedReorderLineResponse(result.ProductId, rounded.Error.Description));
                continue;
            }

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

            Result<PricingVerifiedOffer> resolvedQuote = await pricing.ResolveSelectedOfferForCartAsync(
                result.Offer,
                combined,
                request.CustomerId,
                request.StoreId,
                request.BearerToken,
                cancellationToken);

            if (resolvedQuote.IsFailure)
            {
                skipped.Add(new SkippedReorderLineResponse(
                    result.ProductId,
                    OrderingErrors.PricingQuoteFailed.Description));
                continue;
            }

            VerifiedQuote quote = Map(resolvedQuote.Value);

            Result quantityCheck = CartPricing.ValidateQuantity(facts, quote, combined);
            if (quantityCheck.IsFailure)
            {
                skipped.Add(new SkippedReorderLineResponse(result.ProductId, quantityCheck.Error.Description));
                continue;
            }

            Result<decimal> available = await inventory.GetAvailableQuantityAsync(
                result.ProductId,
                request.StoreId,
                quote.VendorBranchId,
                cancellationToken);
            if (available.IsFailure)
            {
                return Result.Failure<PreparedBatch>(available.Error);
            }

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
                facts,
                quote));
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
}
