using System.Diagnostics;
using Microsoft.Extensions.Logging;
using OrderPro.Modules.Ordering.Domain;
using OrderPro.Modules.Ordering.Domain.Carts;
using OrderPro.Modules.Ordering.Domain.Carts.CartItems;
using OrderPro.Modules.Ordering.Domain.RoutingOperations;
using OrderPro.BuildingBlocks.Application.Clock;
using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.Modules.Ordering.Application.Abstractions.Catalog;
using OrderPro.Modules.Ordering.Application.Abstractions.Data;
using OrderPro.Modules.Ordering.Application.Abstractions.Idempotency;
using OrderPro.Modules.Ordering.Application.Abstractions.Pricing;
using OrderPro.Modules.Ordering.Application.Abstractions.Customers;
using OrderPro.Modules.Ordering.Application.Abstractions.Engagement;
using OrderPro.Modules.Ordering.Application.Carts.Queries.GetCart;
using OrderPro.Modules.Ordering.Application.Orders.Queries.GetOrder;
using CartLookupItem = OrderPro.Modules.Ordering.Application.Abstractions.Catalog.CatalogProductLookupItem;
using OrderPro.Modules.Catalog.PublicApi;
using OrderPro.Modules.Engagement.PublicApi;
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
    IEngagementApi? engagement = null,
    IEngagementDiscountClient? discounts = null,
    ILogger<AddProductsToCartCommandHandler>? logger = null) : ICommandHandler<AddProductsToCartCommand, ReorderResultResponse>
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

        var trace = new AddProductsTrace(request.Lines.Count);
        var total = Stopwatch.StartNew();
        string outcome = "success";
        try
        {
            Result<ReorderResultResponse> result = await HandleTimedAsync(
                request,
                canonicalLines(request),
                trace,
                cancellationToken);
            if (result.IsFailure)
            {
                outcome = "failed";
            }

            return result;
        }
        catch (OperationCanceledException)
        {
            outcome = "timeout";
            throw;
        }
        catch (Exception)
        {
            outcome = "failed";
            throw;
        }
        finally
        {
            total.Stop();
            if (logger?.IsEnabled(LogLevel.Information) == true)
            {
                logger.LogInformation(
                    "add-products traceId={TraceId} outcome={Outcome} inputLines={InputLines} cartLines={CartLines} branches={Branches} reusedFacts={ReusedFacts} factBatches={FactBatches} factFallbacks={FactFallbacks} totalMs={TotalMs} stages={Stages}",
                    Activity.Current?.TraceId.ToString() ?? "none",
                    outcome,
                    trace.InputLines,
                    trace.CartLines,
                    trace.Branches,
                    trace.ReusedFacts,
                    trace.FactBatches,
                    trace.FactFallbacks,
                    total.ElapsedMilliseconds,
                    trace.Format());
            }
        }
    }

    private static PricingProductOfferLine[] canonicalLines(AddProductsToCartCommand request) =>
        request.Lines
            .GroupBy(x => x.ProductId)
            .Select(x => new PricingProductOfferLine(x.Key, x.Sum(v => v.Quantity)))
            .OrderBy(x => x.ProductId)
            .ToArray();

    private async Task<Result<ReorderResultResponse>> HandleTimedAsync(
        AddProductsToCartCommand request,
        PricingProductOfferLine[] canonical,
        AddProductsTrace trace,
        CancellationToken cancellationToken)
    {
        var stage = Stopwatch.StartNew();
        var fingerprint = new { request.CustomerId, request.StoreId, Lines = canonical };
        Result<IdempotencyDecision> evaluated = await CartIdempotency.EvaluateScopedAsync(
            operations,
            request.ActorUserId,
            "add_products_to_cart",
            request.IdempotencyKey,
            fingerprint,
            cancellationToken);

        trace.Mark("idempotency", stage.ElapsedMilliseconds, evaluated.IsFailure ? "failed" : "success");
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
            stage.Restart();
            ReorderResultResponse replayed = await AttachCartAsync(
                new ReorderResultResponse(replay.Value.Value, [], [], true),
                request,
                null,
                trace,
                cancellationToken);
            trace.Mark("attach", stage.ElapsedMilliseconds, "replay");
            return replayed;
        }

        stage.Restart();
        Result<IReadOnlyList<PricingResolvedProductOffer>> discovered = await pricing.ResolveProductOffersAsync(
            request.CustomerId,
            request.StoreId,
            canonical,
            request.BearerToken,
            cancellationToken);

        trace.Mark("offer-selection", stage.ElapsedMilliseconds, discovered.IsFailure ? "failed" : "success");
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

        stage.Restart();
        Result<PreparedBatch> prepared = await PrepareAsync(
            request,
            discovered.Value,
            peek,
            trace,
            cancellationToken);
        trace.Mark("prepare", stage.ElapsedMilliseconds, prepared.IsFailure ? "failed" : "success");
        if (prepared.IsSuccess)
        {
            trace.FactBatches = prepared.Value.FactBatches;
            trace.FactFallbacks = prepared.Value.FactFallbacks;
            trace.Mark("offer-requote", prepared.Value.RequoteMs, "success");
            trace.Mark("stock", prepared.Value.StockMs, "success");
        }
        if (prepared.IsFailure)
        {
            return Result.Failure<ReorderResultResponse>(prepared.Error);
        }

        stage.Restart();
        Result<PersistOutcome> committed = await unitOfWork.ExecuteSerializableAsync(
            ct => PersistAsync(request, fingerprint, prepared.Value, ct),
            CartErrors.ConcurrencyConflict,
            CartErrors.Conflict,
            cancellationToken);
        trace.Mark("persist", stage.ElapsedMilliseconds, committed.IsFailure ? "failed" : "success");
        if (committed.IsFailure || committed.Value.Response.Added.Count == 0)
        {
            return committed.IsFailure
                ? Result.Failure<ReorderResultResponse>(committed.Error)
                : committed.Value.Response;
        }

        stage.Restart();
        ReorderResultResponse attached = await AttachCartAsync(
            committed.Value.Response,
            request,
            prepared.Value,
            trace,
            cancellationToken,
            committed.Value.Cart);
        trace.Mark("attach", stage.ElapsedMilliseconds, "success");
        return attached;
    }

    private async Task<ReorderResultResponse> AttachCartAsync(
        ReorderResultResponse result,
        AddProductsToCartCommand request,
        PreparedBatch? prepared,
        AddProductsTrace trace,
        CancellationToken cancellationToken,
        Cart? committedCart = null)
    {
        IEngagementDiscountClient? pricingClient = engagement is not null
            ? new InProcessEngagementDiscountClient(engagement)
            : discounts;
        if (productLookups is null || branchLookups is null
            || catalogRules is null || customerRules is null || pricingClient is null)
        {
            return result;
        }

        try
        {
            var reload = Stopwatch.StartNew();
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
            trace.CartLines = items.Count;
            trace.Mark("cart-reload", reload.ElapsedMilliseconds, committedCart is null ? "loaded" : "reused");
            Dictionary<Guid, CatalogDiscountFacts> knownFacts = prepared?.Plans
                .GroupBy(plan => plan.ProductId)
                .ToDictionary(group => group.Key, group => group.First().Facts)
                ?? new Dictionary<Guid, CatalogDiscountFacts>();
            trace.ReusedFacts = knownFacts.Count;
            var lookups = Stopwatch.StartNew();
            IReadOnlyDictionary<Guid, CartLookupItem> products = await LoadDisplayProductsAsync(
                productLookups,
                items.Select(item => item.ProductId).ToArray(),
                knownFacts,
                request.BearerToken,
                cancellationToken);
            Guid[] branchIds = [.. items.Select(item => item.VendorBranchId ?? Guid.Empty)
                .Where(id => id != Guid.Empty).Distinct()];
            trace.Branches = branchIds.Length;
            IReadOnlyDictionary<Guid, VendorBranchLookupItem> branches = branchIds.Length == 0
                ? new Dictionary<Guid, VendorBranchLookupItem>()
                : await branchLookups.GetByIdsAsync(branchIds, request.BearerToken, cancellationToken);
            trace.Mark("product-branch-lookup", lookups.ElapsedMilliseconds, "success");
            CartResponse snapshot = CartResponseFactory.Create(cart, items, result.Replayed, products, branches);
            CartResponse priced = await CartDisplayPriceApplier.ApplyCartAsync(
                snapshot,
                catalogRules,
                customerRules,
                pricingClient,
                request.BearerToken,
                cancellationToken,
                knownFacts,
                trace.Mark);
            return result with { Cart = priced };
        }
        catch (Exception exception) when (exception is not OperationCanceledException)
        {
            // The cart has already committed. The client can reload the cart
            // when an optional display dependency fails.
            trace.Mark("attach", 0, "incomplete");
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
        AddProductsTrace trace,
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
        int factBatches = 0;
        int factFallbacks = 0;
        var factsWatch = Stopwatch.StartNew();
        foreach (Guid[] chunk in factIds.Chunk(100))
        {
            factBatches++;
            Result<IReadOnlyList<CatalogProductDiscountFacts>> many = await catalog.GetProductDiscountFactsManyAsync(
                chunk,
                request.CustomerId,
                request.StoreId,
                request.ActorUserId,
                cancellationToken);
            if (many.IsSuccess && chunk.All(id => many.Value.Any(fact => fact.ProductId == id)))
            {
                foreach (CatalogProductDiscountFacts fact in many.Value)
                {
                    factsByProduct[fact.ProductId] = fact;
                }

                continue;
            }

            foreach (Guid productId in chunk)
            {
                factFallbacks++;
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
        trace.Mark("catalog-facts", factsWatch.ElapsedMilliseconds, factFallbacks == 0 ? "batch" : "fallback");
        long requoteMs = 0;
        long stockMs = 0;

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

            // ResolveProductOffers prices Max(requested, offer/catalog minimum) without pack rounding.
            // Reuse only when the empty-cart pack quantity matches that discovery quantity.
            int discoveryQuantity = Math.Max(
                result.RequestedQuantity,
                CartPricing.EffectiveMinimumQuantity(facts, discoveredOffer));
            VerifiedQuote quote;
            if (existingQty == 0 && combined == discoveryQuantity)
            {
                quote = discoveredOffer;
            }
            else
            {
                var requote = Stopwatch.StartNew();
                Result<PricingVerifiedOffer> resolvedQuote = await pricing.ResolveSelectedOfferForCartAsync(
                    result.Offer,
                    combined,
                    request.CustomerId,
                    request.StoreId,
                    request.BearerToken,
                    cancellationToken);
                requoteMs += requote.ElapsedMilliseconds;

                if (resolvedQuote.IsFailure)
                {
                    skipped.Add(new SkippedReorderLineResponse(
                        result.ProductId,
                        OrderingErrors.PricingQuoteFailed.Description));
                    continue;
                }

                quote = Map(resolvedQuote.Value);
            }

            Result quantityCheck = CartPricing.ValidateQuantity(facts, quote, combined);
            if (quantityCheck.IsFailure)
            {
                skipped.Add(new SkippedReorderLineResponse(result.ProductId, quantityCheck.Error.Description));
                continue;
            }

            var stockWatch = Stopwatch.StartNew();
            Result<decimal> available = await inventory.GetAvailableQuantityAsync(
                result.ProductId,
                request.StoreId,
                quote.VendorBranchId,
                cancellationToken);
            stockMs += stockWatch.ElapsedMilliseconds;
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

        return new PreparedBatch(plans, skipped, factBatches, factFallbacks, requoteMs, stockMs);
    }

    private async Task<Result<PersistOutcome>> PersistAsync(
        AddProductsToCartCommand request,
        object fingerprint,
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
        if (cart is null)
        {
            Result<Cart> created = Cart.Create(request.ActorUserId, request.CustomerId, request.StoreId, now);
            if (created.IsFailure)
            {
                return Result.Failure<PersistOutcome>(created.Error);
            }

            cart = created.Value;
            carts.Insert(cart);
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
                if (CartPricing.IsSkippableOfferError(savedItem.Error))
                {
                    skipped.Add(new SkippedReorderLineResponse(plan.ProductId, savedItem.Error.Description));
                    continue;
                }

                return Result.Failure<PersistOutcome>(savedItem.Error);
            }

            added.Add(new ReorderLineResponse(plan.ProductId, plan.AddedQuantity));
        }

        if (added.Count == 0)
        {
            return new PersistOutcome(new ReorderResultResponse(cart.Id, added, skipped, false), cart);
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
            ? Result.Failure<PersistOutcome>(claimed.Error)
            : new PersistOutcome(new ReorderResultResponse(cart.Id, added, skipped, false), cart);
    }

    private sealed record PersistOutcome(ReorderResultResponse Response, Cart Cart);

    private sealed record PreparedLine(
        Guid ProductId,
        int AddedQuantity,
        int ExpectedExistingQuantity,
        int CombinedQuantity,
        CatalogDiscountFacts Facts,
        VerifiedQuote Quote);

    private sealed record PreparedBatch(
        IReadOnlyList<PreparedLine> Plans,
        IReadOnlyList<SkippedReorderLineResponse> Skipped,
        int FactBatches,
        int FactFallbacks,
        long RequoteMs,
        long StockMs);

    private sealed class AddProductsTrace(int inputLines)
    {
        public int InputLines { get; } = inputLines;
        public int CartLines { get; set; }
        public int Branches { get; set; }
        public int ReusedFacts { get; set; }
        public int FactBatches { get; set; }
        public int FactFallbacks { get; set; }
        private readonly List<string> stages = [];

        public void Mark(string name, long milliseconds, string status) =>
            stages.Add($"{name}:{milliseconds}ms:{status}");

        public string Format() => string.Join(",", stages);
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
}
