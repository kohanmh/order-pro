using OrderPro.Modules.Pricing.Application.Vendors.Queries;
using OrderPro.BuildingBlocks.Application.Pagination;
using OrderPro.BuildingBlocks.Application.Storage;

namespace OrderPro.Modules.Pricing.Application.Vendors.Queries.GetAdminVendors;

internal sealed class GetAdminVendorsQueryHandler(
    IVendorQueryRepository repository,
    IStorageProvider storage)
    : IQueryHandler<GetAdminVendorsQuery, PaginatedResult<VendorAdminListItemResponse>>
{
    public async Task<Result<PaginatedResult<VendorAdminListItemResponse>>> Handle(
        GetAdminVendorsQuery request,
        CancellationToken cancellationToken)
    {
        (int page, int pageSize, string term) = PagingNormalizer.Normalize(
            request.Page,
            request.PageSize,
            request.SearchTerm);

        (int totalCount, IReadOnlyList<VendorListRow> rows) = await repository.GetAdminVendorsAsync(term, request.IsActive, page, pageSize, cancellationToken);

        List<VendorAdminListItemResponse> items =
        [
            .. rows.Select(row => new VendorAdminListItemResponse(
                row.Id,
                row.Name,
                row.Code,
                string.IsNullOrEmpty(row.Phone) ? null : row.Phone,
                string.IsNullOrEmpty(row.EconomicCode) ? null : row.EconomicCode,
                string.IsNullOrEmpty(row.ImagePath) ? null : storage.ToPublicPath(row.ImagePath),
                row.IsActive,
                Convert.ToBase64String(row.RowVersion)))
        ];
        return new PaginatedResult<VendorAdminListItemResponse>(items, page, pageSize, totalCount);
    }

    internal sealed record VendorListRow(
        Guid Id,
        string Name,
        string Code,
        string Phone,
        string EconomicCode,
        string ImagePath,
        bool IsActive,
        byte[] RowVersion);
}
