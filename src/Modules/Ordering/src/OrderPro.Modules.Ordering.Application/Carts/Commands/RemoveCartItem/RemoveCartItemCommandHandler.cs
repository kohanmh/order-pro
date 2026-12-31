using OrderPro.BuildingBlocks.Application.Idempotency;
using OrderPro.Modules.Ordering.Domain.Carts;
using OrderPro.Modules.Ordering.Domain.Carts.CartItems;
using Microsoft.Extensions.Logging;
using OrderPro.Modules.Ordering.Application.Abstractions.Data;
using OrderPro.Modules.Ordering.Application.Abstractions.Idempotency;
using OrderPro.Modules.Ordering.Application.Abstractions.Pricing;
using OrderPro.Modules.Ordering.Application.Carts.Queries.GetCart;
using OrderPro.Modules.Catalog.PublicApi;
using OrderPro.Modules.Customers.PublicApi;
using OrderPro.Modules.Engagement.PublicApi;
using OrderPro.Modules.Pricing.PublicApi;
using CartProductLookup = OrderPro.Modules.Ordering.Application.Abstractions.Catalog.CatalogProductLookupItem;

namespace OrderPro.Modules.Ordering.Application.Carts.Commands.RemoveCartItem;

internal sealed class RemoveCartItemCommandHandler(
    ICartCommandRepository carts,
    IBusinessIdempotency<OrderingWriteModule> operations,
    ICatalogQueryApi catalog,
    ICustomerStoreAccessApi customers,
    IEngagementPricingApi engagement,
    IPricingQueryApi pricing,
    IUnitOfWork unitOfWork,
    IDateTimeProvider dateTimeProvider,
    ILogger<RemoveCartItemCommandHandler> logger) : ICommandHandler<RemoveCartItemCommand, CartResponse>
{
    public async Task<Result<CartResponse>> Handle(RemoveCartItemCommand request, CancellationToken cancellationToken)
    {
        var fingerprint = new { request.CartId, request.ItemId };
        Result<EvaluatedIdempotency> evaluated = await CartIdempotency.EvaluateSharedAsync(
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

        bool mutated = false;
        Result<Guid> receipt = await unitOfWork.ExecuteSerializableAsync(
            ct => operations.ExecuteAsync(evaluated.Value.Definition ?? throw new InvalidOperationException("Missing shared receipt definition."), token =>
            {
                carts.RemoveItem(item);
                cart.RemoveItem(item);
                DateTime now = dateTimeProvider.UtcNow;
                cart.Touch(now);
                mutated = true;
                return Task.FromResult(Result.Success(request.ItemId));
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

        return await BuildPricedResponseAsync(cart, request, !mutated, cancellationToken);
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
        try
        {
            (IReadOnlyDictionary<Guid, CartProductLookup> products,
                IReadOnlyDictionary<Guid, VendorBranchLookupItem> branches) = await CartLookups.LoadAsync(
                catalog,
                pricing,
                items.Select(item => item.ProductId),
                items.Select(item => item.VendorBranchId ?? Guid.Empty),
                cancellationToken);
            CartResponse snapshot = CartResponseFactory.Create(
                cart,
                items,
                replayed,
                products,
                branches);
            return await CartDisplayPriceApplier.ApplyCartAsync(
                snapshot,
                catalog,
                customers,
                engagement,
                request.ActorUserId,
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
