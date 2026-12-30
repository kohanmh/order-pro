using OrderPro.Modules.Ordering.Domain.Carts;
using OrderPro.Modules.Ordering.Domain.Carts.CartItems;
using OrderPro.Modules.Ordering.Domain.RoutingOperations;
using OrderPro.Modules.Ordering.Application.Abstractions.Catalog;
using OrderPro.Modules.Ordering.Application.Abstractions.Data;
using OrderPro.Modules.Ordering.Application.Abstractions.Idempotency;
using OrderPro.Modules.Ordering.Application.Abstractions.Pricing;
using OrderPro.Modules.Ordering.Application.Carts.Queries.GetCart;
using OrderPro.Modules.Catalog.PublicApi;
using OrderPro.Modules.Pricing.PublicApi;

namespace OrderPro.Modules.Ordering.Application.Carts.Commands.RepriceCart;

internal sealed class RepriceCartCommandHandler(
    ICartRepository carts,
    IRoutingOperationRepository operations,
    IPricingOfferApi pricing,
    ICatalogQueryApi catalog,
    IUnitOfWork unitOfWork,
    IDateTimeProvider dateTimeProvider) : ICommandHandler<RepriceCartCommand, CartResponse>
{
    public async Task<Result<CartResponse>> Handle(RepriceCartCommand request, CancellationToken cancellationToken)
    {
        var fingerprint = new { request.CartId, request.VendorBranchId };
        Result<IdempotencyDecision> evaluated = await CartIdempotency.EvaluateScopedAsync(
            operations,
            request.ActorUserId,
            "reprice_cart",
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

        CartItem[] targets = cart.Items
            .Where(item =>
                request.VendorBranchId is not Guid branch
                || branch == Guid.Empty
                || item.VendorBranchId == branch)
            .ToArray();

        foreach (CartItem item in targets)
        {
            Result<PricingVerifiedOffer> offer = await pricing.ResolveVerifiedOfferAsync(
                item.VendorProductId,
                item.Quantity,
                cart.CustomerId,
                cart.StoreId,
                request.BearerToken,
                request.PricingUserId,
                request.IsVisitorSession,
                cancellationToken);
            if (offer.IsFailure)
            {
                continue;
            }

            if (cart.StoreId is not Guid storeId || storeId == Guid.Empty)
            {
                continue;
            }

            Result<CatalogProductDiscountFacts> catalogFacts = await catalog.GetProductDiscountFactsAsync(
                offer.Value.ProductId,
                cart.CustomerId,
                storeId,
                request.ActorUserId,
                cancellationToken);
            if (catalogFacts.IsFailure)
            {
                continue;
            }

            CartQuoteApplier.Apply(
                carts,
                cart,
                item,
                Map(offer.Value),
                Map(catalogFacts.Value),
                item.Quantity);
        }

        DateTime now = dateTimeProvider.UtcNow;
        cart.Touch(now);
        Result claimed = CartIdempotency.Claim(
            operations,
            request.ActorUserId,
            "reprice_cart",
            request.IdempotencyKey,
            fingerprint,
            cart.Id,
            now);
        if (claimed.IsFailure)
        {
            return Result.Failure<CartResponse>(claimed.Error);
        }

        Result saved = await unitOfWork.SaveAsync(
            CartErrors.ConcurrencyConflict,
            CartErrors.Conflict,
            cancellationToken);
        return saved.IsFailure
            ? Result.Failure<CartResponse>(saved.Error)
            : CartResponseFactory.Create(cart, cart.Items.ToArray(), false);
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
