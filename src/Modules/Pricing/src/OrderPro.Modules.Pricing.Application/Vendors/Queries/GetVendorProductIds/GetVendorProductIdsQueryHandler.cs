using OrderPro.Modules.Pricing.Application.Vendors.Queries;
using OrderPro.Modules.Pricing.Domain.Vendors;
namespace OrderPro.Modules.Pricing.Application.Vendors.Queries.GetVendorProductIds;

internal sealed class GetVendorProductIdsQueryHandler(IVendorQueryRepository repository)
    : IQueryHandler<GetVendorProductIdsQuery, IReadOnlyList<Guid>>
{
    public async Task<Result<IReadOnlyList<Guid>>> Handle(
        GetVendorProductIdsQuery request,
        CancellationToken cancellationToken)
    {
        bool exists = await repository.IsActiveVendorAsync(request.VendorId, cancellationToken);
        if (!exists)
        {
            return Result.Failure<IReadOnlyList<Guid>>(VendorErrors.NotFound(request.VendorId));
        }

        return Result.Success<IReadOnlyList<Guid>>(await repository.GetVendorProductIdsAsync(request.VendorId, cancellationToken));
    }
}
