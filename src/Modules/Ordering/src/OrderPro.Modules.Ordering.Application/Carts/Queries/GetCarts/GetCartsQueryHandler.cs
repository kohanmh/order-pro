using OrderPro.Modules.Ordering.Application.Carts.Queries.Persistence;
using OrderPro.BuildingBlocks.Application.Pagination;
using OrderPro.Modules.Catalog.PublicApi;
using OrderPro.Modules.Customers.PublicApi;
using OrderPro.Modules.Engagement.PublicApi;
using OrderPro.Modules.Ordering.Application.Abstractions.Pricing;
using OrderPro.Modules.Ordering.Application.Carts.Queries.GetCart;
using OrderPro.Modules.Pricing.PublicApi;
using CatalogProductLookupItem = OrderPro.Modules.Ordering.Application.Abstractions.Catalog.CatalogProductLookupItem;

namespace OrderPro.Modules.Ordering.Application.Carts.Queries.GetCarts;

internal sealed class GetCartsQueryHandler(
    ICartQueryRepository repository,
    ICatalogQueryApi catalogApi,
    ICustomerStoreAccessApi customers,
    IPricingQueryApi pricing,
    IEngagementPricingApi engagement)
    : IQueryHandler<GetCartsQuery, IReadOnlyList<CartListItemResponse>>
{
    public async Task<Result<IReadOnlyList<CartListItemResponse>>> Handle(
        GetCartsQuery request,
        CancellationToken cancellationToken)
    {
        if (request.ActorUserId == Guid.Empty)
        {
            return Result.Failure<IReadOnlyList<CartListItemResponse>>(OrderingErrors.ActorRequired);
        }

        (IReadOnlyList<CartReadRow> carts, IReadOnlyList<CartItemReadRow> items) batch = await repository.GetCartsAsync(request.ActorUserId, request.StoreId, cancellationToken);

        IReadOnlyList<CartReadRow> carts = batch.carts;
        IReadOnlyList<CartItemReadRow> items = batch.items;
        (IReadOnlyDictionary<Guid, CatalogProductLookupItem> products,
            IReadOnlyDictionary<Guid, VendorBranchLookupItem> branches) = await CartLookups.LoadAsync(
            catalogApi,
            pricing,
            items.Select(item => item.ProductId),
            items.Select(item => item.VendorBranchId ?? Guid.Empty),
            cancellationToken);
        ILookup<Guid, CartItemReadRow> grouped = items.ToLookup(x => x.CartId);

        CartResponse[] mapped = [.. carts.Select(cart => CartReadMapper.Map(
            cart,
            grouped[cart.Id],
            false,
            products,
            branches))];
        IReadOnlyList<CartResponse> priced = await CartDisplayPriceApplier.ApplyAsync(
            mapped,
            catalogApi,
            customers,
            engagement,
            request.ActorUserId,
            request.BearerToken,
            cancellationToken);
        CartListItemResponse[] listed = [.. priced.Select(CartListItemResponse.From)];
        (_, _, string term) = PagingNormalizer.Normalize(1, 1, request.SearchTerm);
        if (term.Length == 0)
        {
            return listed;
        }

        return listed.Where(cart => Matches(cart, term)).ToArray();
    }

    private static bool Matches(CartListItemResponse cart, string term) =>
        cart.Id.ToString().Contains(term, StringComparison.OrdinalIgnoreCase)
        || cart.CustomerId.ToString().Contains(term, StringComparison.OrdinalIgnoreCase)
        || (cart.StoreId?.ToString().Contains(term, StringComparison.OrdinalIgnoreCase) ?? false)
        || cart.Currency.Contains(term, StringComparison.OrdinalIgnoreCase)
        || cart.CouponCodes.Any(code => code.Contains(term, StringComparison.OrdinalIgnoreCase))
        || cart.VendorBranches.Any(branch =>
            branch.VendorName.Contains(term, StringComparison.OrdinalIgnoreCase)
            || branch.VendorBranchName.Contains(term, StringComparison.OrdinalIgnoreCase)
            || branch.VendorId.ToString().Contains(term, StringComparison.OrdinalIgnoreCase)
            || branch.VendorBranchId.ToString().Contains(term, StringComparison.OrdinalIgnoreCase)
            || branch.Items.Any(item =>
                item.Product.Name.Contains(term, StringComparison.OrdinalIgnoreCase)
                || item.Product.Id.ToString().Contains(term, StringComparison.OrdinalIgnoreCase)));
}
