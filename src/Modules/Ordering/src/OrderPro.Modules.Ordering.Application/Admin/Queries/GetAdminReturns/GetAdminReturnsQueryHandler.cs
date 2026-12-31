using OrderPro.Modules.Ordering.Application.Admin.Queries.Persistence;
using OrderPro.BuildingBlocks.Application.Pagination;
using OrderPro.Modules.Customers.PublicApi;
using OrderPro.Modules.Ordering.Application.Abstractions.Idempotency;

namespace OrderPro.Modules.Ordering.Application.Admin.Queries.GetAdminReturns;

internal sealed class GetAdminReturnsQueryHandler(
    IAdminQueryRepository repository,
    ICustomerDirectoryApi customers)
    : IQueryHandler<GetAdminReturnsQuery, IReadOnlyList<AdminReturnListItemResponse>>
{
    public async Task<Result<IReadOnlyList<AdminReturnListItemResponse>>> Handle(
        GetAdminReturnsQuery request,
        CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        int limit = OrderingLimit.Clamp(request.Limit);
        string? status = string.IsNullOrWhiteSpace(request.Status) ? null : request.Status.Trim();
        (_, _, string term) = PagingNormalizer.Normalize(1, 1, request.SearchTerm);
        string? search = term.Length == 0 ? null : term;

        Guid[] matchedCustomerIds = [];
        if (search is not null)
        {
            matchedCustomerIds =
            [
                .. (await customers.SearchCustomerIdsAsync(search, cancellationToken))
                    .Where(item => item != Guid.Empty)
                    .Distinct()
            ];
        }

        bool hasCustomerMatch = matchedCustomerIds.Length > 0;
        string[] matchedStatuses = search is null ? [] : OrderingStatusDisplay.ReturnRequestStatusesMatching(search);
        bool hasStatusMatch = matchedStatuses.Length > 0;

        IReadOnlyList<AdminReturnListItemResponse> rows = await repository.GetAdminReturnsAsync(limit, request.OrderId, status, search, hasCustomerMatch, matchedCustomerIds, hasStatusMatch, matchedStatuses, cancellationToken);
        return rows
            .Select(row => row with { Status = OrderingStatusDisplay.ReturnRequest(row.Status) })
            .ToArray();
    }
}
