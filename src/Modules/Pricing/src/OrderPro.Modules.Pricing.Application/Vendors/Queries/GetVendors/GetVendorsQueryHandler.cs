using OrderPro.Modules.Pricing.Application.Vendors.Queries;
using OrderPro.BuildingBlocks.Application.Pagination;
using OrderPro.BuildingBlocks.Application.Storage;

namespace OrderPro.Modules.Pricing.Application.Vendors.Queries.GetVendors;

internal sealed class GetVendorsQueryHandler(
    IVendorQueryRepository repository,
    IStorageProvider storage)
    : IQueryHandler<GetVendorsQuery, PaginatedResult<VendorSummaryResponse>>
{
    public async Task<Result<PaginatedResult<VendorSummaryResponse>>> Handle(
        GetVendorsQuery request,
        CancellationToken cancellationToken)
    {
        (int page, int pageSize, string term) = PagingNormalizer.Normalize(
            request.Page,
            request.PageSize,
            request.SearchTerm);

        (int totalCount, IReadOnlyList<VendorSummaryResponse> items) = await repository.GetVendorsAsync(term, page, pageSize, cancellationToken);

        return new PaginatedResult<VendorSummaryResponse>(
            [.. items.Select(x => x with { ImagePath = ToPublicImagePath(x.ImagePath) })],
            page,
            pageSize,
            totalCount);
    }

    private string? ToPublicImagePath(string? value) =>
        string.IsNullOrEmpty(value) ? null : storage.ToPublicPath(value);
}
