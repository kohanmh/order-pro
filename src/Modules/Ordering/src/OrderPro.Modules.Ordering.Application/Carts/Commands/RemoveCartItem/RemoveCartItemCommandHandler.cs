using OrderPro.Modules.Ordering.Domain.Carts;
using OrderPro.Modules.Ordering.Domain.Carts.CartItems;
using OrderPro.Modules.Ordering.Domain.RoutingOperations;
using OrderPro.BuildingBlocks.Application.Clock;
using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.BuildingBlocks.Domain;
using Microsoft.Extensions.Logging;
using OrderPro.Modules.Ordering.Application.Abstractions.Data;
using OrderPro.Modules.Ordering.Application.Abstractions.Idempotency;
using OrderPro.Modules.Ordering.Application.Abstractions.Pricing;
using OrderPro.Modules.Ordering.Application.Carts.Commands.UpsertCartItem;
using OrderPro.Modules.Ordering.Application.Carts.Queries.GetCart;
using OrderPro.Modules.Catalog.PublicApi;
using OrderPro.Modules.Customers.PublicApi;
using OrderPro.Modules.Engagement.PublicApi;
using OrderPro.Modules.Pricing.PublicApi;
using CartProductLookup = OrderPro.Modules.Ordering.Application.Abstractions.Catalog.CatalogProductLookupItem;

namespace OrderPro.Modules.Ordering.Application.Carts.Commands.RemoveCartItem;

internal sealed class RemoveCartItemCommandHandler(
    ICartRepository carts,
    IRoutingOperationRepository operations,
    ICatalogApi catalog,
    ICustomerApi customers,
    IEngagementApi engagement,
    IPricingApi pricing,
    IUnitOfWork unitOfWork,
    IDateTimeProvider dateTimeProvider,
    ILogger<RemoveCartItemCommandHandler> logger) : ICommandHandler<RemoveCartItemCommand, CartResponse>
{
    public async Task<Result<CartResponse>> Handle(RemoveCartItemCommand request, CancellationToken cancellationToken)
    {
        var fingerprint = new { request.CartId, request.ItemId };
        Result<IdempotencyDecision> evaluated = await CartIdempotency.EvaluateScopedAsync(
            operations,
            request.ActorUserId,
            "remove_cart_item",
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
                : await BuildPricedResponseAsync(replayCart, request, true, cancellationToken);
        }

        Cart? cart = await carts.GetOwnedAsync(request.ActorUserId, request.CartId, cancellationToken);
        if (cart is null)
        {
            return Result.Failure<CartResponse>(CartErrors.NotFound(request.CartId));
        }

        CartItem? item = cart.Items.FirstOrDefault(line => line.Id == request.ItemId);
        if (item is null)
        {
            return Result.Failure<CartResponse>(CartErrors.ItemNotFound);
        }

        carts.RemoveItem(item);
        cart.RemoveItem(item);
        DateTime now = dateTimeProvider.UtcNow;
        cart.Touch(now);
        Result claimed = CartIdempotency.Claim(
            operations,
            request.ActorUserId,
            "remove_cart_item",
            request.IdempotencyKey,
            fingerprint,
            request.ItemId,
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

        return await BuildPricedResponseAsync(cart, request, false, cancellationToken);
    }

    private async Task<CartResponse> BuildPricedResponseAsync(
        Cart cart,
        RemoveCartItemCommand request,
        bool replayed,
        CancellationToken cancellationToken)
    {
        CartItem[] items = [.. cart.Items];
        if (items.Length == 0)
        {
            return CartResponseFactory.Create(cart, items, replayed) with { PricingComplete = true };
        }

        if (string.IsNullOrWhiteSpace(request.BearerToken))
        {
            return CartResponseFactory.Create(cart, items, replayed);
        }

        CartResponse fallback = CartResponseFactory.Create(cart, items, replayed);
        var reads = new UpsertCartItemReadModel(
            catalog,
            pricing,
            customers,
            request.ActorUserId);
        try
        {
            (IReadOnlyDictionary<Guid, CartProductLookup> products,
                IReadOnlyDictionary<Guid, VendorBranchLookupItem> branches) = await CartLookups.LoadAsync(
                reads,
                reads,
                items.Select(item => item.ProductId),
                items.Select(item => item.VendorBranchId ?? Guid.Empty),
                request.BearerToken,
                cancellationToken);
            CartResponse snapshot = CartResponseFactory.Create(
                cart,
                items,
                replayed,
                products,
                branches);
            return await CartDisplayPriceApplier.ApplyCartAsync(
                snapshot,
                reads,
                reads,
                new InProcessEngagementDiscountClient(engagement),
                request.BearerToken,
                cancellationToken);
        }
        catch (Exception exception) when (exception is not OperationCanceledException)
        {
            logger.LogWarning(exception, "Cart {CartId} item removed but display pricing is incomplete", cart.Id);
            return fallback;
        }
    }
}
