using OrderPro.BuildingBlocks.Application.Pagination;
using OrderPro.Modules.Customers.Domain.Stores;
using OrderPro.Modules.Customers.Application.Integrations.Pricing;
using OrderPro.Modules.Customers.Application.Stores.Queries.Vendors;

namespace OrderPro.Modules.Customers.Application.Stores.Queries.GetStoreVendorsWithActivation;

internal sealed class GetStoreVendorsWithActivationQueryHandler(
    IStoreVendorQueryRepository repository,
    IPricingClient pricingClient)
    : IQueryHandler<GetStoreVendorsWithActivationQuery, IReadOnlyList<StoreVendorWithActivationResponse>>
{
    public async Task<Result<IReadOnlyList<StoreVendorWithActivationResponse>>> Handle(
        GetStoreVendorsWithActivationQuery request,
        CancellationToken cancellationToken)
    {

        bool exists = await repository.StoreExistsAsync(request.StoreId, cancellationToken);
        if (!exists)
        {
            return Result.Failure<IReadOnlyList<StoreVendorWithActivationResponse>>(
                StoreErrors.NotFound(request.StoreId));
        }

        HashSet<Guid> activeVendorIds =
        [
            .. await repository.GetActiveStoreVendorIdsAsync(request.StoreId, cancellationToken)
        ];

        IReadOnlyList<ActiveVendorCatalogItem> vendors =
            await pricingClient.ListActiveVendorsAsync(cancellationToken);

        StoreVendorWithActivationResponse[] items =
        [
            .. vendors.Select(vendor => new StoreVendorWithActivationResponse(
                vendor.Id,
                vendor.Name,
                vendor.ImagePath,
                activeVendorIds.Contains(vendor.Id)))
        ];

        (_, _, string term) = PagingNormalizer.Normalize(1, 1, request.SearchTerm);
        if (term.Length == 0)
        {
            return items;
        }

        return items
            .Where(vendor =>
                vendor.Name.Contains(term, StringComparison.OrdinalIgnoreCase)
                || vendor.Id.ToString().Contains(term, StringComparison.OrdinalIgnoreCase))
            .ToArray();
    }
}
