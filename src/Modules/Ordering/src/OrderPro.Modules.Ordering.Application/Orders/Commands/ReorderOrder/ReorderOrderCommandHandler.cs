using OrderPro.Modules.Ordering.Domain.Carts;
using OrderPro.Modules.Ordering.Domain.Carts.CartItems;
using OrderPro.Modules.Ordering.Domain.Orders;
using OrderPro.Modules.Ordering.Domain.Orders.OrderLines;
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
using OrderPro.Modules.Ordering.Application.Carts.Commands.AddProductsToCart;

namespace OrderPro.Modules.Ordering.Application.Orders.Commands.ReorderOrder;

internal sealed class ReorderOrderCommandHandler(
    IOrderRepository orders,
    ICartRepository carts,
    IRoutingOperationRepository operations,
    IPricingQuoteClient pricing,
    ICatalogRuleClient catalogRules,
    IInventoryAvailabilityClient inventory,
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
        Result<IdempotencyDecision> evaluated = await CartIdempotency.EvaluateScopedAsync(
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

        Result<Guid?> replay = CartIdempotency.ReplayOrProceed(evaluated.Value);
        if (replay.IsFailure)
        {
            return Result.Failure<ReorderResultResponse>(replay.Error);
        }

        if (replay.Value.HasValue)
        {
            return new ReorderResultResponse(replay.Value.Value, [], [], true);
        }

        return await unitOfWork.ExecuteSerializableAsync(
            ct => ExecuteAsync(request, fingerprint, ct),
            CartErrors.ConcurrencyConflict,
            CartErrors.Conflict,
            cancellationToken);
    }

    private async Task<Result<ReorderResultResponse>> ExecuteAsync(
        ReorderOrderCommand request,
        object fingerprint,
        CancellationToken cancellationToken)
    {
        Order? order = await orders.GetOwnedAsync(request.ActorUserId, request.OrderId, cancellationToken);
        if (order is null)
        {
            return Result.Failure<ReorderResultResponse>(OrderErrors.NotFound(request.OrderId));
        }

        Cart? cart = await carts.GetByOwnerScopeAsync(
            request.ActorUserId,
            order.CustomerId,
            request.StoreId,
            cancellationToken);

        DateTime now = dateTimeProvider.UtcNow;
        if (cart is null)
        {
            Result<Cart> created = Cart.Create(request.ActorUserId, order.CustomerId, request.StoreId, now);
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

        var currentItems = new ReorderCartIndex(cart.Items);
        var added = new List<ReorderLineResponse>();
        var skipped = new List<SkippedReorderLineResponse>();

        IEnumerable<IGrouping<Guid, OrderLine>> groups = order.Lines.GroupBy(x => x.VendorProductId);
        foreach (IGrouping<Guid, OrderLine> source in groups)
        {
            Guid vendorProductId = source.Key;
            Guid productId = source.First().ProductId;
            int sourceQuantity = source.Sum(v => v.Quantity);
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

            Result<VerifiedQuote> quote = await pricing.ResolveAsync(
                vendorProductId,
                quantity,
                order.CustomerId,
                request.StoreId,
                request.BearerToken,
                cancellationToken);

            if (quote.IsFailure)
            {
                if (CartPricing.IsSkippableOfferError(quote.Error))
                {
                    skipped.Add(new SkippedReorderLineResponse(productId, quote.Error.Description));
                    continue;
                }

                return Result.Failure<ReorderResultResponse>(quote.Error);
            }

            Result<CatalogDiscountFacts> facts = await catalogRules.GetAsync(
                quote.Value.ProductId,
                order.CustomerId,
                request.StoreId,
                request.BearerToken,
                cancellationToken);

            if (facts.IsFailure)
            {
                if (CartPricing.IsSkippableOfferError(facts.Error))
                {
                    skipped.Add(new SkippedReorderLineResponse(productId, facts.Error.Description));
                    continue;
                }

                return Result.Failure<ReorderResultResponse>(facts.Error);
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

                quote = await pricing.ResolveAsync(
                    vendorProductId,
                    quantity,
                    order.CustomerId,
                    request.StoreId,
                    request.BearerToken,
                    cancellationToken);

                if (quote.IsFailure)
                {
                    if (CartPricing.IsSkippableOfferError(quote.Error))
                    {
                        skipped.Add(new SkippedReorderLineResponse(productId, quote.Error.Description));
                        continue;
                    }

                    return Result.Failure<ReorderResultResponse>(quote.Error);
                }

                quantityCheck = CartPricing.ValidateQuantity(facts.Value, quote.Value, quantity);
                if (quantityCheck.IsFailure)
                {
                    skipped.Add(new SkippedReorderLineResponse(productId, quantityCheck.Error.Description));
                    continue;
                }
            }

            Result<decimal> available = await inventory.GetAvailableAsync(
                quote.Value.ProductId,
                request.StoreId,
                quote.Value.VendorBranchId,
                request.BearerToken,
                cancellationToken);
            Result stock = CartInventory.EnsureAvailable(available, quantity);
            if (stock.IsFailure)
            {
                skipped.Add(new SkippedReorderLineResponse(productId, stock.Error.Description));
                continue;
            }

            Result<CartItem> saved = CartQuoteApplier.Apply(
                carts,
                cart,
                existing,
                quote.Value,
                facts.Value,
                quantity);

            if (saved.IsFailure)
            {
                if (CartPricing.IsSkippableOfferError(saved.Error))
                {
                    skipped.Add(new SkippedReorderLineResponse(productId, saved.Error.Description));
                    continue;
                }

                return Result.Failure<ReorderResultResponse>(saved.Error);
            }

            currentItems.Track(saved.Value);
            added.Add(new ReorderLineResponse(quote.Value.ProductId, sourceQuantity));
        }

        cart.Touch(now);
        Result claimed = CartIdempotency.Claim(
            operations,
            request.ActorUserId,
            "reorder_to_cart",
            request.IdempotencyKey,
            fingerprint,
            cart.Id,
            now);

        return claimed.IsFailure
            ? Result.Failure<ReorderResultResponse>(claimed.Error)
            : new ReorderResultResponse(cart.Id, added, skipped, false);
    }
}
