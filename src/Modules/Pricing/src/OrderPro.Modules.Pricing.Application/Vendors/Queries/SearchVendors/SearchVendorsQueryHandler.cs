using OrderPro.Modules.Pricing.Application.Vendors.Queries;
using OrderPro.Modules.Pricing.Domain.Vendors;
using OrderPro.BuildingBlocks.Application.Storage;
using OrderPro.BuildingBlocks.Application.Pagination;

namespace OrderPro.Modules.Pricing.Application.Vendors.Queries.SearchVendors;

internal sealed class SearchVendorsQueryHandler(
    IVendorQueryRepository repository,
    IStorageProvider storage)
    : IQueryHandler<SearchVendorsQuery, SearchVendorsResponse>
{
    private const int DefaultLimit = 20;
    private const int MaxLimit = 100;

    public async Task<Result<SearchVendorsResponse>> Handle(
        SearchVendorsQuery request,
        CancellationToken cancellationToken)
    {
        (_, int limit, string normalizedSearch) = PagingNormalizer.Normalize(1, request.Limit, request.Search, DefaultLimit);

        var cursor = VendorSearchCursor.Decode(request.Cursor);
        if (!string.IsNullOrWhiteSpace(request.Cursor) && cursor is null)
        {
            return Result.Failure<SearchVendorsResponse>(VendorErrors.InvalidCursor);
        }

        string? search = normalizedSearch.Length == 0 ? null : normalizedSearch;

        List<VendorRow> items = await repository.SearchVendorsAsync(search, request.All ? null : cursor?.CreatedAt, request.All ? null : cursor?.Id, request.All ? MaxLimit : limit + 1, cancellationToken);

        if (request.All)
        {
            return new SearchVendorsResponse(items.Select(Map).ToList(), null, false);
        }

        bool hasNextPage = items.Count > limit;
        if (hasNextPage)
        {
            items.RemoveAt(items.Count - 1);
        }

        VendorRow? last = items.LastOrDefault();
        string? nextCursor = hasNextPage && last is not null ? new VendorSearchCursor(last.CreatedAtUtc, last.Id).Encode() : null;

        return new SearchVendorsResponse(items.Select(Map).ToList(), nextCursor, hasNextPage);
    }

    private SearchVendorResponse Map(VendorRow row) =>
        new(
            row.Id,
            row.Name,
            string.IsNullOrEmpty(row.ImagePath) ? null : storage.ToPublicPath(row.ImagePath));

    internal sealed record VendorRow(Guid Id, string Name, string? ImagePath, DateTime CreatedAtUtc);
}
