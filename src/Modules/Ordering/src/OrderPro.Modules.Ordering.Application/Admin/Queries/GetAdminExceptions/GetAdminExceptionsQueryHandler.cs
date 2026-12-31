using OrderPro.Modules.Ordering.Application.Admin.Queries.Persistence;
using OrderPro.BuildingBlocks.Application.Pagination;

namespace OrderPro.Modules.Ordering.Application.Admin.Queries.GetAdminExceptions;

internal sealed class GetAdminExceptionsQueryHandler(IAdminQueryRepository repository)
    : IQueryHandler<GetAdminExceptionsQuery, PaginatedResult<AdminExceptionResponse>>
{
    public async Task<Result<PaginatedResult<AdminExceptionResponse>>> Handle(
        GetAdminExceptionsQuery request,
        CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        (int page, int pageSize, string term) = PagingNormalizer.Normalize(
            request.Page,
            request.PageSize,
            request.SearchTerm);
        string? search = term.Length == 0 ? null : term;
        string[] matchedStatuses = search is null ? [] : OrderingStatusDisplay.OrderExceptionStatusesMatching(search);
        bool hasStatusMatch = matchedStatuses.Length > 0;

        (int totalCount, IReadOnlyList<AdminExceptionResponse> rows) = await repository.GetAdminExceptionsAsync(search, hasStatusMatch, matchedStatuses, page, pageSize, cancellationToken);
        List<AdminExceptionResponse> items =
        [
            .. rows.Select(row => row with { Status = OrderingStatusDisplay.OrderException(row.Status) })
        ];
        return new PaginatedResult<AdminExceptionResponse>(items, page, pageSize, totalCount);
    }
}
