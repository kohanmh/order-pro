using OrderPro.BuildingBlocks.Application.Idempotency;
using OrderPro.Modules.Ordering.Domain.Carts;
using OrderPro.Modules.Ordering.Domain.Carts.CartItems;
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
    ICartCommandRepository carts,
    IBusinessIdempotency<OrderingWriteModule> operations,
    IPricingQueryApi pricing,
    ICatalogQueryApi catalog,
    ICustomerStoreAccessApi customers,
    IEngagementPricingApi engagement,
    IInventoryAvailabilityApi inventory,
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
        Result<EvaluatedIdempotency> evaluated = await CartIdempotency.EvaluateSharedAsync(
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

        var replay = Result.Success<Guid?>(evaluated.Value.ShouldReplay ? evaluated.Value.ResourceId : null);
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
            request.PricingUserId,
            request.IsVisitorSession,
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

        bool mutated = false;
        Result<Guid> receipt = await unitOfWork.ExecuteSerializableAsync(
            ct => operations.ExecuteAsync(evaluated.Value.Definition ?? throw new InvalidOperationException("Missing shared receipt definition."), token =>
            {
                Result<CartItem> savedItem = CartQuoteApplier.Apply(
                    carts,
                    cart,
                    existing,
                    quote,
                    facts,
                    request.Quantity);

                if (savedItem.IsFailure)
                {
                    return Task.FromResult(Result.Failure<Guid>(savedItem.Error));
                }

                DateTime now = dateTimeProvider.UtcNow;
                cart.Touch(now);
                mutated = true;
                return Task.FromResult(Result.Success(savedItem.Value.Id));
            }, ct), CartErrors.ConcurrencyConflict, CartErrors.Conflict, cancellationToken);
        if (receipt.IsFailure)
        {
            return Result.Failure<CartResponse>(receipt.Error);
        }
        if (!mutated)
        {
            // A concurrent request completed after the original inspection; refresh the resource response below.
            Cart? replayedCart = await carts.GetOwnedAsync(request.ActorUserId, request.CartId, cancellationToken);
            if (replayedCart is null)
            {
                return Result.Failure<CartResponse>(CartErrors.NotFound(request.CartId));
            }
            cart = replayedCart;
        }

        return await BuildResponseAsync(
            cart,
            request.ActorUserId,
            request.BearerToken,
            !mutated,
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
        try
        {
            (IReadOnlyDictionary<Guid, OrderPro.Modules.Ordering.Application.Abstractions.Catalog.CatalogProductLookupItem> products,
                IReadOnlyDictionary<Guid, VendorBranchLookupItem> branches) = await CartLookups.LoadAsync(
                catalog,
                pricing,
                items.Select(item => item.ProductId),
                items.Select(item => item.VendorBranchId ?? Guid.Empty),
                cancellationToken);
            CartResponse snapshot = CartResponseFactory.Create(cart, items, replayed, products, branches);
            return await CartDisplayPriceApplier.ApplyCartAsync(
                snapshot,
                catalog,
                customers,
                engagement,
                actorUserId,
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
