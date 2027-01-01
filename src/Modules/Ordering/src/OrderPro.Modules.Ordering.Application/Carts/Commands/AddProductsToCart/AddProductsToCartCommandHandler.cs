using OrderPro.BuildingBlocks.Application.Idempotency;
using OrderPro.Modules.Ordering.Domain.Carts;
using OrderPro.Modules.Ordering.Domain.Carts.CartItems;
using OrderPro.Modules.Ordering.Application.Abstractions.Catalog;
using OrderPro.Modules.Ordering.Application.Abstractions.Data;
using OrderPro.Modules.Ordering.Application.Abstractions.Idempotency;
using OrderPro.Modules.Ordering.Application.Abstractions.Pricing;
using OrderPro.Modules.Ordering.Application.Carts.Commands.ApplyCartDiscountSuggestion;
using OrderPro.Modules.Ordering.Application.Carts.Commands.UpsertCartItem;
using OrderPro.Modules.Ordering.Application.Carts.Queries.GetCart;
using OrderPro.Modules.Ordering.Application.Orders.Queries.GetOrder;
using CartLookupItem = OrderPro.Modules.Ordering.Application.Abstractions.Catalog.CatalogProductLookupItem;
using OrderPro.Modules.Catalog.PublicApi;
using OrderPro.Modules.Customers.PublicApi;
using OrderPro.Modules.Engagement.PublicApi;
using OrderPro.Modules.Inventory.PublicApi;
using OrderPro.Modules.Pricing.PublicApi;

namespace OrderPro.Modules.Ordering.Application.Carts.Commands.AddProductsToCart;

internal sealed class AddProductsToCartCommandHandler(
    ICartCommandRepository carts,
    IBusinessIdempotency<OrderingWriteModule> operations,
    IPricingQueryApi pricing,
    ICatalogQueryApi catalog,
    IInventoryAvailabilityApi inventory,
    IUnitOfWork unitOfWork,
    IDateTimeProvider dateTimeProvider,
    ICustomerStoreAccessApi? customers = null,
    IEngagementPricingApi? engagement = null) : ICommandHandler<AddProductsToCartCommand, ReorderResultResponse>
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

        return await HandleAsync(request, canonicalLines(request), cancellationToken);
    }

    private static PricingProductOfferLine[] canonicalLines(AddProductsToCartCommand request) =>
        request.Lines
            .GroupBy(x => x.ProductId)
            .Select(x => new PricingProductOfferLine(x.Key, x.Sum(v => v.Quantity)))
            .OrderBy(x => x.ProductId)
            .ToArray();

    private async Task<Result<ReorderResultResponse>> HandleAsync(
        AddProductsToCartCommand request,
        PricingProductOfferLine[] canonical,
        CancellationToken cancellationToken)
    {
        object fingerprint = request.SuggestionId is Guid suggestionId
            ? new
            {
                CartId = request.SuggestionCartId,
                SuggestionId = suggestionId,
                VendorBranchId = request.SuggestionVendorBranchId,
                request.ExpectedCartRowVersion
            }
            : new { request.CustomerId, request.StoreId, Lines = canonical };
        Result<EvaluatedIdempotency> evaluated = await CartIdempotency.EvaluateSharedAsync(
            operations,
            request.ActorUserId,
            request.IdempotencyOperation,
            request.IdempotencyKey,
            fingerprint,
            cancellationToken);

        if (evaluated.IsFailure)
        {
            return Result.Failure<ReorderResultResponse>(evaluated.Error);
        }

        var replay = Result.Success<Guid?>(evaluated.Value.ShouldReplay ? evaluated.Value.ResourceId : null);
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
            request.PricingUserId,
            request.IsVisitorSession,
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

        if (request.RequireAllLines && prepared.Value.Skipped.Count > 0)
        {
            return Result.Failure<ReorderResultResponse>(
                SuggestionApplyErrors.FromSkip(prepared.Value.Skipped[0].ReasonCode));
        }

        Result<PersistOutcome> committed = await unitOfWork.ExecuteSerializableAsync(
            ct => OrderingIdempotency.ExecuteWithinTransactionAsync(operations, IdempotencyDecision.Proceed() with { Definition = evaluated.Value.Definition },
                (claim, token) => PersistAsync(request, claim, prepared.Value, token), (replayId, token) => Task.FromResult<Result<PersistOutcome>>(new PersistOutcome(new ReorderResultResponse(replayId, [], [], true), null)), ct, allowNoReceipt: true),
            CartErrors.ConcurrencyConflict,
            CartErrors.Conflict,
            cancellationToken);
        if (committed.IsSuccess && committed.Value.Response.Replayed)
        {
            return await AttachCartAsync(committed.Value.Response, request, null, cancellationToken);
        }
        if (committed.IsFailure || committed.Value.Response.Added.Count == 0)
        {
            return committed.IsFailure
                ? Result.Failure<ReorderResultResponse>(committed.Error)
                : committed.Value.Response;
        }

        return await AttachCartAsync(
            committed.Value.Response,
            request,
            prepared.Value,
            cancellationToken,
            committed.Value.Cart);
    }

    private async Task<ReorderResultResponse> AttachCartAsync(
        ReorderResultResponse result,
        AddProductsToCartCommand request,
        PreparedBatch? prepared,
        CancellationToken cancellationToken,
        Cart? committedCart = null)
    {
        if (customers is null || engagement is null)
        {
            return result;
        }

        try
        {
            Cart? cart = committedCart;
            if (cart is null || cart.Id != result.CartId)
            {
                cart = await carts.GetOwnedAsync(request.ActorUserId, result.CartId, cancellationToken);
            }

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

            // Display reads go through module PublicApi contracts (in-process),
            // not Ordering HttpClient abstractions.
            var reads = new UpsertCartItemReadModel(catalog, pricing, customers, request.ActorUserId);
            IReadOnlyDictionary<Guid, CartLookupItem> products = await LoadDisplayProductsAsync(
                reads,
                items.Select(item => item.ProductId).ToArray(),
                knownFacts,
                request.BearerToken,
                cancellationToken);
            Guid[] branchIds = [.. items.Select(item => item.VendorBranchId ?? Guid.Empty)
                .Where(id => id != Guid.Empty).Distinct()];
            IReadOnlyDictionary<Guid, VendorBranchLookupItem> branches = branchIds.Length == 0
                ? new Dictionary<Guid, VendorBranchLookupItem>()
                : await ((IVendorBranchLookupClient)reads).GetByIdsAsync(
                    branchIds, request.BearerToken, cancellationToken);
            CartResponse snapshot = CartResponseFactory.Create(cart, items, result.Replayed, products, branches);
            CartResponse priced = await CartDisplayPriceApplier.ApplyCartAsync(
                snapshot,
                catalog,
                customers,
                engagement,
                request.ActorUserId,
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
        var products = new Dictionary<Guid, CartLookupItem>();
        foreach ((Guid id, CatalogDiscountFacts facts) in knownFacts)
        {
            if (productIds.Contains(id))
            {
                products[id] = new CartLookupItem(
                    id,
                    facts.ProductName,
                    facts.ProductSku,
                    facts.Unit,
                    OrderUnitDisplay.ToFa(facts.Unit));
            }
        }

        Guid[] missing = [.. productIds.Where(id => !products.ContainsKey(id))];
        if (missing.Length == 0)
        {
            return products;
        }

        IReadOnlyDictionary<Guid, CartLookupItem> fetchedProducts =
            await productLookups.GetByIdsAsync(missing, bearerToken, cancellationToken);
        foreach ((Guid id, CartLookupItem item) in fetchedProducts)
        {
            products[id] = item;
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
        Guid[] factIds = discovered
            .Where(result => result.Offer is not null)
            .Select(result => result.ProductId)
            .Distinct()
            .ToArray();
        var factsByProduct = new Dictionary<Guid, CatalogProductDiscountFacts>();
        foreach (Guid[] chunk in factIds.Chunk(100))
        {
            Result<IReadOnlyList<CatalogProductDiscountFacts>> many = await catalog.GetProductDiscountFactsManyAsync(
                chunk,
                request.CustomerId,
                request.StoreId,
                request.ActorUserId,
                cancellationToken);
            if (many.IsSuccess)
            {
                foreach (CatalogProductDiscountFacts fact in many.Value)
                {
                    if (chunk.Contains(fact.ProductId))
                    {
                        factsByProduct[fact.ProductId] = fact;
                    }
                }
            }

            IEnumerable<Guid> missing = many.IsSuccess
                ? chunk.Where(id => !factsByProduct.ContainsKey(id))
                : chunk;
            foreach (Guid productId in missing)
            {
                Result<CatalogProductDiscountFacts> one = await catalog.GetProductDiscountFactsAsync(
                    productId,
                    request.CustomerId,
                    request.StoreId,
                    request.ActorUserId,
                    cancellationToken);
                if (one.IsSuccess)
                {
                    factsByProduct[one.Value.ProductId] = one.Value;
                }
            }
        }

        var pending = new List<PendingStockLine>();
        foreach (PricingResolvedProductOffer result in discovered)
        {
            if (result.Offer is null)
            {
                skipped.Add(new SkippedReorderLineResponse(result.ProductId, result.SkipReason ?? "offer_unavailable"));
                continue;
            }

            if (!factsByProduct.TryGetValue(result.ProductId, out CatalogProductDiscountFacts? catalogFacts))
            {
                skipped.Add(new SkippedReorderLineResponse(
                    result.ProductId,
                    OrderingErrors.CatalogFactsFailed.Description));
                continue;
            }

            CatalogDiscountFacts facts = Map(catalogFacts);
            VerifiedQuote discoveredOffer = Map(result.Offer);

            int existingQty = peek?.Items.FirstOrDefault(item =>
                    item.ProductId == result.ProductId
                    && item.VendorBranchId == result.Offer.VendorBranchId)
                ?.Quantity ?? 0;

            Result<int> combinedResult = CartPricing.CombineAddedQuantity(
                existingQty,
                result.RequestedQuantity,
                facts,
                discoveredOffer);
            if (combinedResult.IsFailure)
            {
                skipped.Add(new SkippedReorderLineResponse(result.ProductId, combinedResult.Error.Description));
                continue;
            }

            int combined = combinedResult.Value;

            // ResolveProductOffers prices Max(requested, offer/catalog minimum) without pack rounding.
            // Reuse only when the empty-cart pack quantity matches that discovery quantity
            // AND the discovered price is still inside its validity window at use time.
            // An expired price or a tier-crossing quantity must be re-quoted.
            int discoveryQuantity = Math.Max(
                result.RequestedQuantity,
                CartPricing.EffectiveMinimumQuantity(facts, discoveredOffer));
            DateTime now = dateTimeProvider.UtcNow;
            bool priceStillValid = discoveredOffer.ValidFromUtc <= now
                && (discoveredOffer.ValidUntilUtc is null || discoveredOffer.ValidUntilUtc > now);
            VerifiedQuote quote;
            if (existingQty == 0 && combined == discoveryQuantity && priceStillValid)
            {
                quote = discoveredOffer;
            }
            else
            {
                Result<PricingVerifiedOffer> resolvedQuote = await pricing.ResolveSelectedOfferForCartAsync(
                    result.Offer,
                    combined,
                    request.CustomerId,
                    request.StoreId,
                    request.BearerToken,
                    request.PricingUserId,
                    request.IsVisitorSession,
                    cancellationToken);

                if (resolvedQuote.IsFailure)
                {
                    skipped.Add(new SkippedReorderLineResponse(
                        result.ProductId,
                        OrderingErrors.PricingQuoteFailed.Description));
                    continue;
                }

                quote = Map(resolvedQuote.Value);
            }

            if (quote.VendorProductId != discoveredOffer.VendorProductId
                || quote.VendorBranchId != discoveredOffer.VendorBranchId
                || quote.VendorId != discoveredOffer.VendorId)
            {
                skipped.Add(new SkippedReorderLineResponse(
                    result.ProductId,
                    CartErrors.OfferUnavailable.Description));
                continue;
            }

            Result quantityCheck = CartPricing.ValidateQuantity(facts, quote, combined);
            if (quantityCheck.IsFailure)
            {
                skipped.Add(new SkippedReorderLineResponse(result.ProductId, quantityCheck.Error.Description));
                continue;
            }

            pending.Add(new PendingStockLine(
                result.ProductId,
                result.RequestedQuantity,
                existingQty,
                combined,
                facts,
                quote));
        }

        InventoryAvailabilityKey[] keys =
        [
            .. pending
                .Select(line => new InventoryAvailabilityKey(line.ProductId, line.Quote.VendorBranchId))
                .Distinct()
        ];
        InventoryAvailabilityLookup lookup = keys.Length == 0
            ? InventoryAvailabilityLookup.Empty
            : await inventory.LookupAvailableQuantitiesAsync(request.StoreId, keys, cancellationToken);

        foreach (PendingStockLine line in pending)
        {
            var key = new InventoryAvailabilityKey(line.ProductId, line.Quote.VendorBranchId);
            Result<decimal> available = lookup.QuantityOrFailure(key, CartErrors.InventoryUnavailable);
            if (available.IsFailure)
            {
                if (request.AllowPartialStockFailures)
                {
                    skipped.Add(new SkippedReorderLineResponse(line.ProductId, available.Error.Code));
                    continue;
                }

                return Result.Failure<PreparedBatch>(available.Error);
            }

            Result stock = CartInventory.EnsureAvailable(available, line.Combined);
            if (stock.IsFailure)
            {
                if (request.AllowPartialStockFailures)
                {
                    skipped.Add(new SkippedReorderLineResponse(line.ProductId, stock.Error.Code));
                    continue;
                }

                return Result.Failure<PreparedBatch>(stock.Error);
            }

            plans.Add(new PreparedLine(
                line.ProductId,
                line.RequestedQuantity,
                line.ExistingQty,
                line.Combined,
                line.Facts,
                line.Quote));
        }

        return new PreparedBatch(plans, skipped);
    }

    private async Task<Result<PersistOutcome>> PersistAsync(
        AddProductsToCartCommand request,
        Action<Guid> claim,
        PreparedBatch prepared,
        CancellationToken cancellationToken)
    {
        // One tracked read with Items; do not re-query GetOwnedAsync / GetItemByOfferAsync.
        Cart? cart = await carts.GetByOwnerScopeAsync(
            request.ActorUserId,
            request.CustomerId,
            request.StoreId,
            cancellationToken);

        DateTime now = dateTimeProvider.UtcNow;
        if (!string.IsNullOrWhiteSpace(request.ExpectedCartRowVersion))
        {
            if (cart is null)
            {
                return Result.Failure<PersistOutcome>(CartErrors.ConcurrencyConflict);
            }

            Result version = RowVersionParser.EnsureMatch(cart.RowVersion, request.ExpectedCartRowVersion);
            if (version.IsFailure)
            {
                return Result.Failure<PersistOutcome>(CartErrors.ConcurrencyConflict);
            }
        }

        if (cart is null)
        {
            Result<Cart> created = Cart.Create(request.ActorUserId, request.CustomerId, request.StoreId, now);
            if (created.IsFailure)
            {
                return Result.Failure<PersistOutcome>(created.Error);
            }

            cart = created.Value;
            carts.Add(cart);
        }

        var added = new List<ReorderLineResponse>();
        var skipped = new List<SkippedReorderLineResponse>(prepared.Skipped);

        foreach (PreparedLine plan in prepared.Plans)
        {
            CartItem? existing = cart.Items.FirstOrDefault(item =>
                item.ProductId == plan.ProductId
                && item.VendorBranchId == plan.Quote.VendorBranchId);

            int liveExisting = existing?.Quantity ?? 0;
            if (liveExisting != plan.ExpectedExistingQuantity)
            {
                return Result.Failure<PersistOutcome>(CartErrors.ConcurrencyConflict);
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
                if (!request.RequireAllLines && CartPricing.IsSkippableOfferError(savedItem.Error))
                {
                    skipped.Add(new SkippedReorderLineResponse(plan.ProductId, savedItem.Error.Description));
                    continue;
                }

                return Result.Failure<PersistOutcome>(
                    request.RequireAllLines
                        ? SuggestionApplyErrors.FromSkip(savedItem.Error.Code)
                        : savedItem.Error);
            }

            added.Add(new ReorderLineResponse(plan.ProductId, plan.AddedQuantity));
        }

        if (request.RequireAllLines && (skipped.Count > 0 || added.Count != prepared.Plans.Count))
        {
            return Result.Failure<PersistOutcome>(SuggestionApplyErrors.ProductUnavailable);
        }

        if (added.Count == 0)
        {
            return new PersistOutcome(new ReorderResultResponse(cart.Id, added, skipped, false), cart);
        }

        cart.Touch(now);
        claim(cart.Id);
        return new PersistOutcome(new ReorderResultResponse(cart.Id, added, skipped, false), cart);
    }

    private sealed record PersistOutcome(ReorderResultResponse Response, Cart? Cart);

    private sealed record PendingStockLine(
        Guid ProductId,
        int RequestedQuantity,
        int ExistingQty,
        int Combined,
        CatalogDiscountFacts Facts,
        VerifiedQuote Quote);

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
