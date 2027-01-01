using OrderPro.BuildingBlocks.Application.Pagination;
using OrderPro.Modules.Customers.Domain.Stores;
using OrderPro.Modules.Customers.Application.Integrations.Pricing;
using OrderPro.Modules.Customers.Application.Stores.Queries.Vendors;

namespace OrderPro.Modules.Customers.Application.Stores.Queries.GetStoreVendorBranches;

internal sealed class GetStoreVendorBranchesQueryHandler(
    IStoreVendorQueryRepository repository,
    IPricingClient pricingClient)
    : IQueryHandler<GetStoreVendorBranchesQuery, IReadOnlyList<StoreVendorBranchResponse>>
{
    public async Task<Result<IReadOnlyList<StoreVendorBranchResponse>>> Handle(
        GetStoreVendorBranchesQuery request,
        CancellationToken cancellationToken)
    {

        bool exists = await repository.StoreExistsAsync(request.StoreId, cancellationToken);
        if (!exists)
        {
            return Result.Failure<IReadOnlyList<StoreVendorBranchResponse>>(StoreErrors.NotFound(request.StoreId));
        }

        IReadOnlyList<StoreBranchStatusRow> rows = await repository.GetStoreBranchStatusRowsAsync(request.StoreId, cancellationToken);

        IReadOnlyDictionary<Guid, VendorBranchLookup> names = await StoreVendorBranchNameComposer.LoadAsync(
            pricingClient,
            rows.Select(item => item.VendorBranchId),
            cancellationToken);

        var ambiguousCodes = names.Values
            .GroupBy(branch => StoreBranchStatusRow.CompanyCode(branch.Code))
            .Where(group => group.Count() > 1)
            .Select(group => group.Key)
            .ToHashSet();

        Dictionary<int, string?> statuses = [];
        if (rows.Count > 0)
        {
            StoreBranchStatusRow source = rows[0];
            string[] nationalCodes = source.NationalCodeVariants();
            int[] companies = [.. names.Values
                .Select(branch => StoreBranchStatusRow.CompanyCode(branch.Code))
                .OfType<int>()
                .Where(code => code != source.OwnerCompanyId && !ambiguousCodes.Contains(code))];

            if (companies.Length > 0 && nationalCodes.Length > 0 &&
                !string.IsNullOrWhiteSpace(source.TagCode) && !string.IsNullOrWhiteSpace(source.PostalCode))
            {
                IReadOnlyList<BranchCustomerStatus> matches = await repository.GetBranchCustomerStatusesAsync(
                    companies, nationalCodes, source.TagCode, source.PostalCode, cancellationToken);
                statuses = StoreBranchStatusRow.UniqueStatuses(matches);
            }
        }

        (_, _, string term) = PagingNormalizer.Normalize(1, 1, request.SearchTerm);
        StoreVendorBranchResponse[] items =
        [
            .. rows.Select(item =>
            {
                (string vendorName, string vendorBranchName, string vendorBranchCode) =
                    StoreVendorBranchNameComposer.Names(names, item.VendorBranchId);
                return new StoreVendorBranchResponse(
                    item.Id,
                    item.StoreId,
                    item.VendorId,
                    item.VendorBranchId,
                    vendorName,
                    vendorBranchName,
                    vendorBranchCode,
                    item.Resolve(names.GetValueOrDefault(item.VendorBranchId), ambiguousCodes, statuses));
            })
        ];

        if (term.Length == 0)
        {
            return items;
        }

        return items
            .Where(item =>
                item.VendorName.Contains(term, StringComparison.OrdinalIgnoreCase)
                || item.VendorBranchName.Contains(term, StringComparison.OrdinalIgnoreCase)
                || item.VendorBranchCode.Contains(term, StringComparison.OrdinalIgnoreCase)
                || item.Id.ToString().Contains(term, StringComparison.OrdinalIgnoreCase)
                || item.VendorId.ToString().Contains(term, StringComparison.OrdinalIgnoreCase)
                || item.VendorBranchId.ToString().Contains(term, StringComparison.OrdinalIgnoreCase))
            .ToArray();
    }
}
