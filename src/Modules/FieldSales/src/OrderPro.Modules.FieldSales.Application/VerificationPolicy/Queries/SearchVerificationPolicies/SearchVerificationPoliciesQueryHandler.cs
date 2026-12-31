using OrderPro.Modules.FieldSales.Application.Verification.Queries.Persistence;
using OrderPro.BuildingBlocks.Application.Data;
using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.FieldSales.Domain;
using OrderPro.BuildingBlocks.Application.Pagination;

namespace OrderPro.Modules.FieldSales.Application.Verification.Queries.SearchVerificationPolicies;

internal sealed class SearchVerificationPoliciesQueryHandler(IVerificationPolicyQueryRepository queries)
    : IQueryHandler<SearchVerificationPoliciesQuery, SearchVerificationPoliciesResponse>
{
    private const int DefaultLimit = 20;
    private const int MaxLimit = 100;

    public async Task<Result<SearchVerificationPoliciesResponse>> Handle(
        SearchVerificationPoliciesQuery request,
        CancellationToken cancellationToken)
    {
        (_, int limit, string normalizedSearch) = PagingNormalizer.Normalize(1, request.Limit, request.Search, DefaultLimit);

        var cursor = VerificationPolicySearchCursor.Decode(request.Cursor);
        if (!string.IsNullOrWhiteSpace(request.Cursor) && cursor is null)
        {
            return Result.Failure<SearchVerificationPoliciesResponse>(FieldSalesErrors.InvalidCursor);
        }

        string? search = normalizedSearch.Length == 0 ? null : normalizedSearch;

        List<PolicyRow> items = await queries.SearchVerificationPoliciesAsync(request, search, cursor, request.All ? MaxLimit : limit + 1, cancellationToken);

        if (request.All)
        {
            return new SearchVerificationPoliciesResponse(items.Select(Map).ToList(), null, false);
        }

        bool hasNextPage = items.Count > limit;
        if (hasNextPage)
        {
            items.RemoveAt(items.Count - 1);
        }

        PolicyRow? last = items.LastOrDefault();
        string? nextCursor = hasNextPage && last is not null
            ? new VerificationPolicySearchCursor(last.CreatedAtUtc, last.Id).Encode()
            : null;

        return new SearchVerificationPoliciesResponse(items.Select(Map).ToList(), nextCursor, hasNextPage);
    }

    private static SearchVerificationPolicyResponse Map(PolicyRow row) => new(row.Id, row.Name);


}
