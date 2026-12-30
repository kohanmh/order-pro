using OrderPro.Modules.Pricing.Application.VendorBranches.Queries;

using OrderPro.Modules.Pricing.Domain.VendorBranches;
namespace OrderPro.Modules.Pricing.Application.VendorBranches.Queries.SearchVendorBranches;

internal sealed class SearchVendorBranchesQueryHandler(IVendorBranchQueryRepository repository)
    : IQueryHandler<SearchVendorBranchesQuery, SearchVendorBranchesResponse>
{
    private const int DefaultLimit = 20;
    private const int MaxLimit = 100;

    public async Task<Result<SearchVendorBranchesResponse>> Handle(
        SearchVendorBranchesQuery request,
        CancellationToken cancellationToken)
    {
        int limit = request.Limit <= 0 ? DefaultLimit : Math.Min(request.Limit, MaxLimit);

        var cursor = VendorBranchSearchCursor.Decode(request.Cursor);
        if (!string.IsNullOrWhiteSpace(request.Cursor) && cursor is null)
        {
            return Result.Failure<SearchVendorBranchesResponse>(VendorBranchErrors.InvalidCursor);
        }

        string? search = string.IsNullOrWhiteSpace(request.Search) ? null : request.Search.Trim();
        Guid? vendorId = request.VendorId is null || request.VendorId == Guid.Empty
            ? null
            : request.VendorId;

        List<BranchRow> items = await repository.SearchVendorBranchesAsync(vendorId, search, request.All ? null : cursor?.Name, request.All ? null : cursor?.Id, request.All ? MaxLimit : limit + 1, cancellationToken);

        if (request.All)
        {
            return new SearchVendorBranchesResponse(
                items.Select(Map).ToList(),
                null,
                false);
        }

        bool hasNextPage = items.Count > limit;
        if (hasNextPage)
        {
            items.RemoveAt(items.Count - 1);
        }

        BranchRow? last = items.LastOrDefault();
        string? nextCursor = hasNextPage && last is not null
            ? new VendorBranchSearchCursor(last.Name, last.Id).Encode()
            : null;

        return new SearchVendorBranchesResponse(items.Select(Map).ToList(), nextCursor, hasNextPage);
    }

    private static SearchVendorBranchResponse Map(BranchRow row) =>
        new(row.Id, row.VendorId, row.Name, row.Code);

    internal sealed record BranchRow(Guid Id, Guid VendorId, string Name, string Code);
}
