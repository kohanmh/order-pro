using OrderPro.Modules.Pricing.Application.VendorProducts.Queries;

namespace OrderPro.Modules.Pricing.Application.VendorProducts.Queries.GetActiveVendorOwners;

internal sealed class GetActiveVendorOwnersQueryHandler(IVendorProductQueryRepository repository)
    : IQueryHandler<GetActiveVendorOwnersQuery, IReadOnlyList<ActiveVendorOwnerResponse>>
{
    public async Task<Result<IReadOnlyList<ActiveVendorOwnerResponse>>> Handle(
        GetActiveVendorOwnersQuery request,
        CancellationToken cancellationToken)
    {
        Guid[] productIds = [.. request.ProductIds.Where(id => id != Guid.Empty).Distinct()];
        if (productIds.Length == 0)
        {
            return Array.Empty<ActiveVendorOwnerResponse>();
        }

        return Result.Success<IReadOnlyList<ActiveVendorOwnerResponse>>(await repository.GetActiveVendorOwnersAsync(productIds, cancellationToken));

    }
}
