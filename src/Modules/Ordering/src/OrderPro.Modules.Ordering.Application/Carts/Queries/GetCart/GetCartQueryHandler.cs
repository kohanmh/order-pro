using OrderPro.Modules.Ordering.Application.Carts.Queries.Persistence;
using OrderPro.Modules.Ordering.Domain.Carts;
using OrderPro.Modules.Catalog.PublicApi;
using OrderPro.Modules.Customers.PublicApi;
using OrderPro.Modules.Engagement.PublicApi;
using OrderPro.Modules.Ordering.Application.Abstractions.Pricing;
using OrderPro.Modules.Pricing.PublicApi;
using CatalogProductLookupItem = OrderPro.Modules.Ordering.Application.Abstractions.Catalog.CatalogProductLookupItem;

namespace OrderPro.Modules.Ordering.Application.Carts.Queries.GetCart;

internal sealed class GetCartQueryHandler(
    ICartQueryRepository repository,
    ICatalogQueryApi catalog,
    IPricingQueryApi pricing,
    ICustomerStoreAccessApi customers,
    IEngagementPricingApi engagement)
    : IQueryHandler<GetCartQuery, CartResponse>
{
    public async Task<Result<CartResponse>> Handle(GetCartQuery request, CancellationToken cancellationToken)
    {
        if (request.ActorUserId == Guid.Empty)
        {
            return Result.Failure<CartResponse>(OrderingErrors.ActorRequired);
        }

        (CartReadRow? cart, IReadOnlyList<CartItemReadRow> items) batch = await repository.GetCartAsync(request.CartId, request.ActorUserId, cancellationToken);

        CartReadRow? cart = batch.cart;
        if (cart is null)
        {
            return Result.Failure<CartResponse>(CartErrors.NotFound(request.CartId));
        }

        IReadOnlyList<CartItemReadRow> items = batch.items;

        (IReadOnlyDictionary<Guid, CatalogProductLookupItem> products,
            IReadOnlyDictionary<Guid, VendorBranchLookupItem> branches) = await CartLookups.LoadAsync(
            catalog,
            pricing,
            items.Select(item => item.ProductId),
            items.Select(item => item.VendorBranchId ?? Guid.Empty),
            cancellationToken);

        return await CartDisplayPriceApplier.ApplyCartAsync(
            CartReadMapper.Map(cart, items, false, products, branches),
            catalog,
            customers,
            engagement,
            request.ActorUserId,
            request.BearerToken,
            cancellationToken);
    }
}
