using OrderPro.Modules.Customers.Domain.Customers;
using OrderPro.Modules.Customers.Application.Customers.Queries.Access;

namespace OrderPro.Modules.Customers.Application.Stores.Queries.GetStoreVendorBranchMappings;

internal sealed class GetStoreVendorBranchMappingsQueryHandler(IAccessQueryRepository repository)
    : IQueryHandler<GetStoreVendorBranchMappingsQuery, IReadOnlyList<StoreVendorBranchMappingResponse>>
{
    public async Task<Result<IReadOnlyList<StoreVendorBranchMappingResponse>>> Handle(
        GetStoreVendorBranchMappingsQuery request,
        CancellationToken cancellationToken)
    {
        if (request.StoreId == Guid.Empty)
        {
            return Array.Empty<StoreVendorBranchMappingResponse>();
        }

        StoreVendorBranchMappingResponse[] rows = [.. (await repository.GetOrderableBranchLinksAsync(request.StoreId, cancellationToken))
            .Where(row => row.VendorBranchId != Guid.Empty && row.VendorId != Guid.Empty)
            .Select(row => new StoreVendorBranchMappingResponse(row.VendorBranchId, row.VendorId)).Distinct()];

        bool ambiguous = rows
            .GroupBy(row => row.VendorId)
            .Any(group => group.Select(row => row.VendorBranchId).Distinct().Skip(1).Any());
        if (ambiguous)
        {
            return Result.Failure<IReadOnlyList<StoreVendorBranchMappingResponse>>(CustomerErrors.OrderableBranchAmbiguous);
        }

        return rows;
    }
}
