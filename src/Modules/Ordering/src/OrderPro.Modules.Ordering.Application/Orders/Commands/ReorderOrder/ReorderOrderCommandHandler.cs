using OrderPro.BuildingBlocks.Application.Idempotency;
using OrderPro.Modules.Ordering.Domain.Carts;
using OrderPro.Modules.Ordering.Domain.Carts.CartItems;
using OrderPro.Modules.Ordering.Domain.Orders;
using OrderPro.Modules.Ordering.Domain.Orders.OrderLines;
using OrderPro.Modules.Ordering.Application.Abstractions.Catalog;
using OrderPro.Modules.Ordering.Application.Abstractions.Data;
using OrderPro.Modules.Ordering.Application.Abstractions.Idempotency;
using OrderPro.Modules.Ordering.Application.Abstractions.Pricing;
using OrderPro.Modules.Ordering.Application.Carts;
using OrderPro.Modules.Ordering.Application.Carts.Commands.AddProductsToCart;
using OrderPro.Modules.Catalog.PublicApi;
using OrderPro.Modules.Customers.PublicApi;
using OrderPro.Modules.Inventory.PublicApi;
using OrderPro.Modules.Pricing.PublicApi;

namespace OrderPro.Modules.Ordering.Application.Orders.Commands.ReorderOrder;

internal sealed class ReorderOrderCommandHandler(
    IOrderCommandRepository orders,
    ICartCommandRepository carts,
    IBusinessIdempotency<OrderingWriteModule> operations,
    ICustomerCheckoutApi customers,
    IPricingOfferApi pricing,
    ICatalogQueryApi catalog,
    IInventoryAvailabilityApi inventory,
    IUnitOfWork unitOfWork,
    IDateTimeProvider dateTimeProvider) : ICommandHandler<ReorderOrderCommand, ReorderResultResponse>
{
    public async Task<Result<ReorderResultResponse>> Handle(
        ReorderOrderCommand request,
        CancellationToken cancellationToken)
    {
        if (request.StoreId == Guid.Empty)
        {
            return Result.Failure<ReorderResultResponse>(OrderErrors.StoreRequired);
        }

        var fingerprint = new { request.OrderId, request.StoreId };
        Result<EvaluatedIdempotency> evaluated = await CartIdempotency.EvaluateSharedAsync(
            operations,
            request.ActorUserId,
            "reorder_to_cart",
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
            return new ReorderResultResponse(replay.Value.Value, [], [], true);
        }

        Order? order = await orders.GetOwnedAsync(request.ActorUserId, request.OrderId, cancellationToken);
        if (order is null)
        {
            return Result.Failure<ReorderResultResponse>(OrderErrors.NotFound(request.OrderId));
        }

        Cart? snapshot = await carts.GetByOwnerScopeAsync(
            request.ActorUserId, order.CustomerId, request.StoreId, cancellationToken);
        Result<PreparedReorder> prepared = await PrepareAsync(request, order, snapshot, cancellationToken);
        if (prepared.IsFailure)
        {
            return Result.Failure<ReorderResultResponse>(prepared.Error);
        }

        return await customers.WithActiveStoreAsync(
            order.CustomerId,
            request.StoreId,
            gateToken => unitOfWork.ExecuteSerializableAsync(
                ct => OrderingIdempotency.ExecuteWithinTransactionAsync(operations, IdempotencyDecision.Proceed() with { Definition = evaluated.Value.Definition },
                (claim, token) => ExecuteAsync(request, claim, order.CustomerId, prepared.Value, token), (replayId, token) => Task.FromResult<Result<ReorderResultResponse>>(new ReorderResultResponse(replayId, [], [], true)), ct),
                CartErrors.ConcurrencyConflict,
                CartErrors.Conflict,
                gateToken),
            cancellationToken);
    }

    private async Task<Result<PreparedReorder>> PrepareAsync(
        ReorderOrderCommand request,
        Order order,
        Cart? snapshot,
        CancellationToken cancellationToken)
    {
        var currentItems = new ReorderCartIndex(snapshot?.Items ?? []);
        var plans = new List<PreparedLine>();
        var skipped = new List<SkippedReorderLineResponse>();

        IGrouping<Guid, OrderLine>[] groups = [.. order.Lines
            .Where(line => line.PricingSource != "volume_gift").GroupBy(line => line.VendorProductId)];
        var initialRequests = new List<VerifiedQuoteRequest>(groups.Length);
        foreach (IGrouping<Guid, OrderLine> source in groups)
        {
            try
            {
                initialRequests.Add(new VerifiedQuoteRequest(source.Key,
                    checked((currentItems.FindHistoricalOffer(source.Key)?.Quantity ?? 0)
                        + source.Sum(line => line.Quantity))));
            }
            catch (OverflowException)
            {
                skipped.Add(new SkippedReorderLineResponse(
                    source.First().ProductId, CartErrors.InvalidQuantity.Description));
            }
        }

        var initialQuotes = new Dictionary<VerifiedQuoteRequest, VerifiedQuote>();
        foreach (VerifiedQuoteRequest[] batch in initialRequests.Chunk(500))
        {
            Result<IReadOnlyList<PricingVerifiedOffer>> resolved = await pricing.ResolveVerifiedOffersAsync(
                order.CustomerId,
                request.StoreId,
                [.. batch.Select(item => new PricingVerifiedOfferRequest(item.VendorProductId, item.Quantity))],
                request.BearerToken,
                request.PricingUserId,
                request.IsVisitorSession,
                cancellationToken);
            if (resolved.IsFailure || resolved.Value.Count != batch.Length
                || resolved.Value.Where((quote, index) =>
                    quote.VendorProductId != batch[index].VendorProductId).Any())
            {
                continue;
            }

            for (int index = 0; index < batch.Length; index++)
            {
                initialQuotes[batch[index]] = Map(resolved.Value[index]);
            }
        }

        Result<IReadOnlyList<CatalogProductDiscountFacts>> catalogFacts =
            await catalog.GetProductDiscountFactsManyAsync(
                [.. groups.SelectMany(group => group).Select(line => line.ProductId).Distinct()],
                order.CustomerId,
                request.StoreId,
                request.ActorUserId,
                cancellationToken);
        Dictionary<Guid, CatalogDiscountFacts> allFacts = catalogFacts.IsSuccess
            ? catalogFacts.Value
                .GroupBy(item => item.ProductId)
                .ToDictionary(group => group.Key, group => Map(group.First()))
            : [];

        foreach (IGrouping<Guid, OrderLine> source in groups)
        {
            Guid vendorProductId = source.Key;
            Guid productId = source.First().ProductId;
            int sourceQuantity;
            try
            {
                sourceQuantity = source.Sum(v => v.Quantity);
            }
            catch (OverflowException)
            {
                continue;
            }
            CartItem? existing = currentItems.FindHistoricalOffer(vendorProductId);
            int quantity;
            try
            {
                quantity = checked((existing?.Quantity ?? 0) + sourceQuantity);
            }
            catch (OverflowException)
            {
                skipped.Add(new SkippedReorderLineResponse(productId, CartErrors.InvalidQuantity.Description));
                continue;
            }

            Result<VerifiedQuote> quote = initialQuotes.TryGetValue(
                new VerifiedQuoteRequest(vendorProductId, quantity), out VerifiedQuote? initialQuote)
                ? Result.Success(initialQuote)
                : await ResolveQuoteAsync(
                    vendorProductId,
                    quantity,
                    order.CustomerId,
                    request.StoreId,
                    request.BearerToken,
                    request.PricingUserId,
                    request.IsVisitorSession,
                    cancellationToken);

            if (quote.IsFailure)
            {
                if (CartPricing.IsSkippableOfferError(quote.Error))
                {
                    skipped.Add(new SkippedReorderLineResponse(productId, quote.Error.Description));
                    continue;
                }

                return Result.Failure<PreparedReorder>(quote.Error);
            }

            if (quote.Value.VendorProductId != vendorProductId || quote.Value.ProductId != productId)
            {
                skipped.Add(new SkippedReorderLineResponse(productId, CartErrors.OfferUnavailable.Description));
                continue;
            }

            if (existing is not null && (existing.VendorBranchId != quote.Value.VendorBranchId
                || existing.VendorId != quote.Value.VendorId))
            {
                skipped.Add(new SkippedReorderLineResponse(productId, CartErrors.OfferUnavailable.Description));
                continue;
            }

            Result<CatalogDiscountFacts> facts = allFacts.TryGetValue(
                quote.Value.ProductId, out CatalogDiscountFacts? fact)
                ? Result.Success(fact)
                : await ResolveFactsAsync(
                    quote.Value.ProductId,
                    order.CustomerId,
                    request.StoreId,
                    request.ActorUserId,
                    cancellationToken);

            if (facts.IsFailure)
            {
                if (CartPricing.IsSkippableOfferError(facts.Error))
                {
                    skipped.Add(new SkippedReorderLineResponse(productId, facts.Error.Description));
                    continue;
                }

                return Result.Failure<PreparedReorder>(facts.Error);
            }

            Result quantityCheck = CartPricing.ValidateQuantity(facts.Value, quote.Value, quantity);
            if (quantityCheck.IsFailure)
            {
                skipped.Add(new SkippedReorderLineResponse(productId, quantityCheck.Error.Description));
                continue;
            }

            existing ??= currentItems.FindCurrentOffer(quote.Value.ProductId, quote.Value.VendorBranchId);
            if (existing is not null && quantity == sourceQuantity)
            {
                try
                {
                    quantity = checked(existing.Quantity + sourceQuantity);
                }
                catch (OverflowException)
                {
                    skipped.Add(new SkippedReorderLineResponse(productId, CartErrors.InvalidQuantity.Description));
                    continue;
                }

                quote = await ResolveQuoteAsync(
                    vendorProductId,
                    quantity,
                    order.CustomerId,
                    request.StoreId,
                    request.BearerToken,
                    request.PricingUserId,
                    request.IsVisitorSession,
                    cancellationToken);

                if (quote.IsFailure)
                {
                    if (CartPricing.IsSkippableOfferError(quote.Error))
                    {
                        skipped.Add(new SkippedReorderLineResponse(productId, quote.Error.Description));
                        continue;
                    }

                    return Result.Failure<PreparedReorder>(quote.Error);
                }

                if (quote.Value.VendorProductId != vendorProductId || quote.Value.ProductId != productId)
                {
                    skipped.Add(new SkippedReorderLineResponse(productId, CartErrors.OfferUnavailable.Description));
                    continue;
                }

                if (existing.VendorBranchId != quote.Value.VendorBranchId
                    || existing.VendorId != quote.Value.VendorId)
                {
                    skipped.Add(new SkippedReorderLineResponse(productId, CartErrors.OfferUnavailable.Description));
                    continue;
                }

                quantityCheck = CartPricing.ValidateQuantity(facts.Value, quote.Value, quantity);
                if (quantityCheck.IsFailure)
                {
                    skipped.Add(new SkippedReorderLineResponse(productId, quantityCheck.Error.Description));
                    continue;
                }
            }

            plans.Add(new PreparedLine(productId, sourceQuantity, quantity,
                existing?.Id, existing?.Quantity ?? 0, quote.Value, facts.Value));
        }

        Dictionary<(Guid ProductId, Guid VendorBranchId), decimal> stockByOffer = [];
        foreach ((Guid ProductId, Guid VendorBranchId) key in plans
            .Select(plan => (plan.Quote.ProductId, plan.Quote.VendorBranchId))
            .Distinct())
        {
            Result<decimal> stocked = await inventory.GetAvailableQuantityAsync(
                key.ProductId,
                request.StoreId,
                key.VendorBranchId,
                cancellationToken);
            if (stocked.IsSuccess)
            {
                stockByOffer[key] = stocked.Value;
            }
        }

        var availablePlans = new List<PreparedLine>(plans.Count);
        foreach (PreparedLine plan in plans)
        {
            Result<decimal> available = stockByOffer.TryGetValue(
                (plan.Quote.ProductId, plan.Quote.VendorBranchId), out decimal stocked)
                ? Result.Success(stocked)
                : await inventory.GetAvailableQuantityAsync(
                    plan.Quote.ProductId,
                    request.StoreId,
                    plan.Quote.VendorBranchId,
                    cancellationToken);
            Result stock = CartInventory.EnsureAvailable(available, plan.Quantity);
            if (stock.IsSuccess)
            {
                availablePlans.Add(plan);
                continue;
            }

            skipped.Add(new SkippedReorderLineResponse(plan.ProductId, stock.Error.Description));
        }

        return new PreparedReorder(snapshot?.Id,
            snapshot is null ? null : SnapshotItems(snapshot.Items), availablePlans, skipped);
    }

    private async Task<Result<ReorderResultResponse>> ExecuteAsync(
        ReorderOrderCommand request,
        Action<Guid> claim,
        Guid customerId,
        PreparedReorder prepared,
        CancellationToken cancellationToken)
    {
        Cart? cart = await carts.GetByOwnerScopeAsync(
            request.ActorUserId, customerId, request.StoreId, cancellationToken);
        if (cart?.Id != prepared.CartId ||
            cart is not null && SnapshotItems(await carts.ListItemsAsync(cart.Id, cancellationToken))
                != prepared.ItemsFingerprint)
        {
            return Result.Failure<ReorderResultResponse>(CartErrors.ConcurrencyConflict);
        }

        DateTime now = dateTimeProvider.UtcNow;
        if (cart is null)
        {
            Result<Cart> created = Cart.Create(request.ActorUserId, customerId, request.StoreId, now);
            if (created.IsFailure)
            {
                return Result.Failure<ReorderResultResponse>(created.Error);
            }

            cart = created.Value;
            carts.Add(cart);
        }

        var added = new List<ReorderLineResponse>();
        var skipped = new List<SkippedReorderLineResponse>(prepared.Skipped);
        var currentItems = new ReorderCartIndex(cart.Items);
        foreach (PreparedLine plan in prepared.Plans)
        {
            CartItem? existing = plan.ExistingItemId is Guid itemId
                ? cart.Items.FirstOrDefault(item => item.Id == itemId)
                : currentItems.FindCurrentOffer(plan.Quote.ProductId, plan.Quote.VendorBranchId);
            if (existing?.Id != plan.ExistingItemId || (existing?.Quantity ?? 0) != plan.ExpectedQuantity)
            {
                return Result.Failure<ReorderResultResponse>(CartErrors.ConcurrencyConflict);
            }

            Result<CartItem> saved = CartQuoteApplier.Apply(
                carts, cart, existing, plan.Quote, plan.Facts, plan.Quantity);
            if (saved.IsFailure)
            {
                if (CartPricing.IsSkippableOfferError(saved.Error))
                {
                    skipped.Add(new SkippedReorderLineResponse(plan.ProductId, saved.Error.Description));
                    continue;
                }

                return Result.Failure<ReorderResultResponse>(saved.Error);
            }

            currentItems.Track(saved.Value);
            added.Add(new ReorderLineResponse(plan.Quote.ProductId, plan.AddedQuantity));
        }

        cart.Touch(now);
        claim(cart.Id);
        return new ReorderResultResponse(cart.Id, added, skipped, false);
    }

    private async Task<Result<VerifiedQuote>> ResolveQuoteAsync(
        Guid vendorProductId,
        int quantity,
        Guid customerId,
        Guid storeId,
        string bearer,
        Guid pricingUserId = default,
        bool isVisitorSession = false,
        CancellationToken cancellationToken = default)
    {
        Result<PricingVerifiedOffer> offer = await pricing.ResolveVerifiedOfferAsync(
            vendorProductId,
            quantity,
            customerId,
            storeId,
            bearer,
            pricingUserId,
            isVisitorSession,
            cancellationToken);
        return offer.IsFailure
            ? Result.Failure<VerifiedQuote>(offer.Error)
            : Map(offer.Value);
    }

    private async Task<Result<CatalogDiscountFacts>> ResolveFactsAsync(
        Guid productId,
        Guid customerId,
        Guid storeId,
        Guid actorUserId,
        CancellationToken cancellationToken)
    {
        Result<CatalogProductDiscountFacts> facts = await catalog.GetProductDiscountFactsAsync(
            productId,
            customerId,
            storeId,
            actorUserId,
            cancellationToken);
        return facts.IsFailure
            ? Result.Failure<CatalogDiscountFacts>(facts.Error)
            : Map(facts.Value);
    }

    private static string SnapshotItems(IEnumerable<CartItem> items) => string.Join('|', items
        .OrderBy(item => item.Id)
        .Select(item => $"{item.Id:N}:{item.VendorProductId:N}:{item.VendorBranchId:N}:{item.Quantity}:{item.PriceId:N}:{item.UnitPriceMinorUnits}"));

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

    private sealed record PreparedLine(Guid ProductId, int AddedQuantity, int Quantity,
        Guid? ExistingItemId, int ExpectedQuantity, VerifiedQuote Quote, CatalogDiscountFacts Facts);

    private sealed record PreparedReorder(Guid? CartId, string? ItemsFingerprint,
        IReadOnlyList<PreparedLine> Plans, IReadOnlyList<SkippedReorderLineResponse> Skipped);
}
