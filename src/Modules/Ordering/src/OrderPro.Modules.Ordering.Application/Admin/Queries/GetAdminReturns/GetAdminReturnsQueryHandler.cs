using OrderPro.BuildingBlocks.Application.Pagination;
using OrderPro.Modules.Customers.PublicApi;
using OrderPro.Modules.Ordering.Application.Abstractions.Idempotency;

namespace OrderPro.Modules.Ordering.Application.Admin.Queries.GetAdminReturns;

internal sealed class GetAdminReturnsQueryHandler(
    IDbConnectionFactory dbConnectionFactory,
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

        await using DbConnection connection = await dbConnectionFactory.OpenConnectionAsync(cancellationToken);
        const string sql =
            """
            SELECT TOP (@Limit)
                r.Id,
                r.OrderId,
                r.CustomerId,
                r.Status,
                r.CreatedAtUtc,
                (SELECT COUNT(1) FROM [ordering].ReturnLines AS l WHERE l.ReturnId = r.Id) AS LineCount
            FROM [ordering].ReturnRequests AS r
            WHERE (@OrderId IS NULL OR r.OrderId = @OrderId)
              AND (@Status IS NULL OR r.Status = @Status)
              AND (
                    @Search IS NULL
                    OR CONVERT(nvarchar(36), r.Id) LIKE N'%' + @Search + N'%'
                    OR CONVERT(nvarchar(36), r.OrderId) LIKE N'%' + @Search + N'%'
                    OR CONVERT(nvarchar(36), r.CustomerId) LIKE N'%' + @Search + N'%'
                    OR ISNULL(r.Status, N'') LIKE N'%' + @Search + N'%'
                    OR (@HasCustomerMatch = 1 AND r.CustomerId IN @CustomerIds)
                    OR (@HasStatusMatch = 1 AND r.Status IN @Statuses)
                  )
            ORDER BY r.CreatedAtUtc DESC, r.Id DESC;
            """;

        List<AdminReturnListItemResponse> rows = (await connection.QueryAsync<AdminReturnListItemResponse>(new CommandDefinition(
            sql,
            new
            {
                Limit = limit,
                request.OrderId,
                Status = status,
                Search = search,
                HasCustomerMatch = hasCustomerMatch ? 1 : 0,
                CustomerIds = hasCustomerMatch ? matchedCustomerIds : [Guid.Empty],
                HasStatusMatch = hasStatusMatch ? 1 : 0,
                Statuses = hasStatusMatch ? matchedStatuses : [string.Empty]
            }, cancellationToken: cancellationToken))).AsList();
        return rows
            .Select(row => row with { Status = OrderingStatusDisplay.ReturnRequest(row.Status) })
            .ToArray();
    }
}
