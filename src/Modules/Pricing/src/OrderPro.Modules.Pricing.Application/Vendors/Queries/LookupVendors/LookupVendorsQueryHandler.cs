using OrderPro.Modules.Pricing.Application.Vendors.Queries;
namespace OrderPro.Modules.Pricing.Application.Vendors.Queries.LookupVendors;

internal sealed class LookupVendorsQueryHandler(IVendorQueryRepository repository)
    : IQueryHandler<LookupVendorsQuery, IReadOnlyList<VendorLookupResponse>>
{
    public async Task<Result<IReadOnlyList<VendorLookupResponse>>> Handle(
        LookupVendorsQuery request,
        CancellationToken cancellationToken)
    {
        if (request.VendorIds is null || request.VendorIds.Count == 0)
        {
            return Result.Success<IReadOnlyList<VendorLookupResponse>>([]);
        }

        Guid[] distinctIds = [.. request.VendorIds.Distinct()];

        IReadOnlyList<VendorLookupResponse> items = await repository.LookupVendorsAsync(distinctIds, cancellationToken);

        return Result.Success<IReadOnlyList<VendorLookupResponse>>(items);
    }
}