using OrderPro.Modules.Ordering.Domain;
using OrderPro.Modules.Ordering.Domain.Carts;
using OrderPro.Modules.Ordering.Domain.Carts.CartItems;
using OrderPro.Modules.Ordering.Domain.RoutingOperations;
using OrderPro.BuildingBlocks.Application.Clock;
using OrderPro.BuildingBlocks.Application.Messaging;
using Microsoft.Extensions.Logging;
using OrderPro.Modules.Ordering.Application.Abstractions.Catalog;
using OrderPro.Modules.Ordering.Application.Abstractions.Data;
using OrderPro.Modules.Ordering.Application.Abstractions.Idempotency;
using OrderPro.Modules.Ordering.Application.Abstractions.Pricing;
using OrderPro.Modules.Ordering.Application.Carts.Queries.GetCart;
using OrderPro.Modules.Catalog.PublicApi;
using OrderPro.Modules.Customers.PublicApi;
using OrderPro.Modules.Engagement.PublicApi;
using OrderPro.Modules.Inventory.PublicApi;
using OrderPro.Modules.Pricing.PublicApi;

namespace OrderPro.Modules.Ordering.Application.Carts.Commands.UpsertCartItem;

internal sealed class UpsertCartItemCommandHandler(
    ICartRepository carts,
    IRoutingOperationRepository operations,
    IPricingApi pricing,
    ICatalogApi catalog,
    ICustomerApi customers,
    IEngagementApi engagement,
    IInventoryApi inventory,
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
            Cart? replayCart = await carts.GetOwnedAsync(request.ActorUserId, request.CartId, cancellationToken);
            return replayCart is null
                ? Result.Failure<CartResponse>(CartErrors.NotFound(request.CartId))
                : await BuildResponseAsync(
                    replayCart,
                    request.ActorUserId,
                    request.BearerToken,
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

        Result<PricingVerifiedOffer> resolvedQuote = await pricing.ResolveVerifiedOfferAsync(
            request.VendorProductId,
            request.Quantity,
            cart.CustomerId,
            cart.StoreId,
            request.BearerToken,
            cancellationToken);

        if (resolvedQuote.IsFailure)
        {
            return Result.Failure<CartResponse>(OrderingErrors.PricingQuoteFailed);
        }

        VerifiedQuote quote = Map(resolvedQuote.Value);
        if (cart.StoreId is not Guid storeId || storeId == Guid.Empty)
        {
            return Result.Failure<CartResponse>(CartErrors.OfferSnapshotIncomplete);
        }

        Result<CatalogProductDiscountFacts> catalogFacts = await catalog.GetProductDiscountFactsAsync(
            quote.ProductId,
            cart.CustomerId,
            storeId,
            request.ActorUserId,
            cancellationToken);

        if (catalogFacts.IsFailure)
        {
            return Result.Failure<CartResponse>(OrderingErrors.CatalogFactsFailed);
        }

        CatalogDiscountFacts facts = Map(catalogFacts.Value);
        Result quantityCheck = CartPricing.ValidateQuantity(facts, quote, request.Quantity);
        if (quantityCheck.IsFailure)
        {
            return Result.Failure<CartResponse>(quantityCheck.Error);
        }

        CartItem? existing = cart.Items.FirstOrDefault(item =>
            item.ProductId == quote.ProductId
            && item.VendorBranchId == quote.VendorBranchId);

        bool increasing = existing is null || request.Quantity > existing.Quantity;
        if (logger.IsEnabled(LogLevel.Information))
        {
            string direction = "decrease";
            if (existing is null)
            {
                direction = "add";
            }
            else if (increasing)
            {
                direction = "increase";
            }

            logger.LogInformation(
                "Cart item quantity {Direction}: cart={CartId} product={ProductId} from={FromQuantity} to={ToQuantity} stockChecked={StockChecked}",
                direction,
                cart.Id,
                quote.ProductId,
                existing?.Quantity ?? 0,
                request.Quantity,
                increasing);
        }

        if (increasing)
        {
            Result<decimal> available = await inventory.GetAvailableQuantityAsync(
                quote.ProductId,
                storeId,
                quote.VendorBranchId,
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
            quote,
            facts,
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
                quote.ProductId,
                quote.VendorProductId,
                request.Quantity);
        }

        return await BuildResponseAsync(
            cart,
            request.ActorUserId,
            request.BearerToken,
            false,
            new Dictionary<Guid, CatalogDiscountFacts> { [facts.ProductId] = facts },
            cancellationToken);
    }

    private async Task<CartResponse> BuildResponseAsync(
        Cart cart,
        Guid actorUserId,
        string bearer,
        bool replayed,
        CancellationToken cancellationToken) =>
        await BuildResponseAsync(cart, actorUserId, bearer, replayed, null, cancellationToken);

    private async Task<CartResponse> BuildResponseAsync(
        Cart cart,
        Guid actorUserId,
        string bearer,
        bool replayed,
        IReadOnlyDictionary<Guid, CatalogDiscountFacts>? knownFacts,
        CancellationToken cancellationToken)
    {
        CartItem[] items = [.. cart.Items];
        CartResponse fallback = CartResponseFactory.Create(cart, items, replayed);
        var reads = new UpsertCartItemReadModel(catalog, pricing, customers, actorUserId);
        try
        {
            (IReadOnlyDictionary<Guid, OrderPro.Modules.Ordering.Application.Abstractions.Catalog.CatalogProductLookupItem> products,
                IReadOnlyDictionary<Guid, VendorBranchLookupItem> branches) = await CartLookups.LoadAsync(
                reads,
                reads,
                items.Select(item => item.ProductId),
                items.Select(item => item.VendorBranchId ?? Guid.Empty),
                bearer,
                cancellationToken);
            CartResponse snapshot = CartResponseFactory.Create(cart, items, replayed, products, branches);
            return await CartDisplayPriceApplier.ApplyCartAsync(
                snapshot,
                reads,
                reads,
                new InProcessEngagementDiscountClient(engagement),
                bearer,
                cancellationToken,
                knownFacts);
        }
        catch (Exception exception) when (exception is not OperationCanceledException)
        {
            logger.LogWarning(exception, "Cart {CartId} was saved but display pricing is incomplete", cart.Id);
            return fallback;
        }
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
