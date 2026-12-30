using OrderPro.Modules.Pricing.Application.Vendors.Queries;
namespace OrderPro.Modules.Pricing.Application.Vendors.Queries.GetVendorDirectory;

internal sealed class GetVendorDirectoryQueryHandler(IVendorQueryRepository repository)
    : IQueryHandler<GetVendorDirectoryQuery, IReadOnlyList<VendorDirectoryResponse>>
{
    public async Task<Result<IReadOnlyList<VendorDirectoryResponse>>> Handle(
        GetVendorDirectoryQuery request,
        CancellationToken cancellationToken)
    {
        return Result.Success<IReadOnlyList<VendorDirectoryResponse>>(await repository.GetVendorDirectoryAsync(cancellationToken));

    }
}
