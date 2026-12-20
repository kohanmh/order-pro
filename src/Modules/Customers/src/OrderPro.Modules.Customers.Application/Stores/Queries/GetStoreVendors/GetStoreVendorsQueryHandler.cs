using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.BuildingBlocks.Application.Pagination;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.Customers.Application.Integrations.Pricing;
using OrderPro.Modules.Customers.Application.Stores.Queries.Vendors;

namespace OrderPro.Modules.Customers.Application.Stores.Queries.GetStoreVendors;

internal sealed class GetStoreVendorsQueryHandler(
    IStoreVendorQueryRepository repository,
    IPricingClient pricingClient)
    : IQueryHandler<GetStoreVendorsQuery, PaginatedResult<StoreVendorResponse>>
{
    public async Task<Result<PaginatedResult<StoreVendorResponse>>> Handle(
        GetStoreVendorsQuery request,
        CancellationToken cancellationToken)
    {
        (int page, int pageSize, string term) = PagingNormalizer.Normalize(
            request.Page,
            request.PageSize,
            request.SearchTerm);

        (int totalCount, IReadOnlyList<StoreVendorListRow> rows) = await repository.GetStoreVendorPageAsync(request.StoreId, request.VendorId, term, page, pageSize, cancellationToken);

        if (rows.Count == 0)
        {
            return Result.Success(new PaginatedResult<StoreVendorResponse>(
                [], page, pageSize, totalCount));
        }

        Guid[] vendorIds = [.. rows.Select(r => r.VendorId).Distinct()];

        IReadOnlyList<VendorResponse> vendors =
            await pricingClient.GetVendorsAsync(vendorIds, cancellationToken);

        var vendorBranches = vendors
            .GroupBy(v => v.VendorId)
            .ToDictionary(
                g => g.Key,
                g => g.ToDictionary(x => x.BranchId, x => x.BranchName));

        var items = rows
            .Select(r => new StoreVendorResponse(
                r.Id,
                r.StoreId,
                r.StoreName,
                r.VendorId,
                GetVendorName(vendors, r.VendorId),
                r.VendorBranchId,
                GetBranchName(vendorBranches, r.VendorId, r.VendorBranchId)))
            .ToList();

        return Result.Success(new PaginatedResult<StoreVendorResponse>(
            items, page, pageSize, totalCount));
    }

    private static string GetVendorName(IReadOnlyList<VendorResponse> vendors, Guid vendorId)
        => vendors.FirstOrDefault(v => v.VendorId == vendorId)?.VendorName ?? "Unknown";

    private static string GetBranchName(
        Dictionary<Guid, Dictionary<Guid, string>> vendorBranches,
        Guid vendorId,
        Guid branchId)
    {
        if (vendorBranches.TryGetValue(vendorId, out Dictionary<Guid, string>? branches)
            && branches.TryGetValue(branchId, out string? name))
        {
            return name;
        }
        return "Unknown";
    }
}
