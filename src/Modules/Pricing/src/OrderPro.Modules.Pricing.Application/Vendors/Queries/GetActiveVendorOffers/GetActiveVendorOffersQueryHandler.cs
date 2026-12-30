using OrderPro.Modules.Pricing.Application.Vendors.Queries;
using OrderPro.Modules.Pricing.Application.VendorBranches.Queries.GetActiveBranchProducts;

namespace OrderPro.Modules.Pricing.Application.Vendors.Queries.GetActiveVendorOffers;

internal sealed class GetActiveVendorOffersQueryHandler(IVendorQueryRepository repository)
    : IQueryHandler<GetActiveVendorOffersQuery, IReadOnlyList<ActiveBranchProductResponse>>
{
    public async Task<Result<IReadOnlyList<ActiveBranchProductResponse>>> Handle(
        GetActiveVendorOffersQuery request,
        CancellationToken cancellationToken)
    {
        Guid[] productIds = [.. request.ProductIds.Where(id => id != Guid.Empty).Distinct()];
        if (request.VendorId == Guid.Empty || productIds.Length == 0)
        {
            return Array.Empty<ActiveBranchProductResponse>();
        }

        IReadOnlyList<ActiveBranchProductResponse> offers = await repository.GetActiveVendorOffersAsync(request.VendorId, productIds, cancellationToken);

        return Result.Success<IReadOnlyList<ActiveBranchProductResponse>>(offers);
    }
}
