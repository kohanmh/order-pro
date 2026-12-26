using OrderPro.Modules.Customers.Domain.Customers;
using OrderPro.BuildingBlocks.Application.Pagination;

namespace OrderPro.Modules.Customers.Application.Customers.Queries.GetCustomerCreditLedger;

internal sealed class GetCustomerCreditLedgerQueryHandler(IDbConnectionFactory dbConnectionFactory)
    : IQueryHandler<GetCustomerCreditLedgerQuery, PaginatedResult<CustomerCreditLedgerResponse>>
{
    public async Task<Result<PaginatedResult<CustomerCreditLedgerResponse>>> Handle(
        GetCustomerCreditLedgerQuery request,
        CancellationToken cancellationToken)
    {
        (int page, int pageSize, string term) = PagingNormalizer.Normalize(
            request.Page,
            request.PageSize,
            request.SearchTerm,
            20);
        string? search = term.Length == 0 ? null : term;

        await using DbConnection connection = await dbConnectionFactory.OpenConnectionAsync(cancellationToken);

        if (request.CustomerId is Guid customerId)
        {
            const string existsSql =
                """
                SELECT CASE WHEN EXISTS (
                    SELECT 1 FROM [customers].Customers
                    WHERE Id = @CustomerId AND IsDeleted = 0) THEN 1 ELSE 0 END;
                """;
            bool exists = await connection.ExecuteScalarAsync<bool>(new CommandDefinition(existsSql, new { CustomerId = customerId }, cancellationToken: cancellationToken));
            if (!exists)
            {
                return Result.Failure<PaginatedResult<CustomerCreditLedgerResponse>>(
                    CustomerErrors.NotFound(customerId));
            }
        }

        string? changeType = string.IsNullOrWhiteSpace(request.ChangeType)
            ? null
            : request.ChangeType.Trim();
        string? orderNumber = string.IsNullOrWhiteSpace(request.OrderNumber)
            ? null
            : request.OrderNumber.Trim();

        const string baseSql =
            """
            FROM [customers].CustomerCreditLedgers AS l
            INNER JOIN [customers].Customers AS c ON c.Id = l.CustomerId
            WHERE (@CustomerId IS NULL OR l.CustomerId = @CustomerId)
              AND c.IsDeleted = 0
              AND (@ChangeType IS NULL OR l.ChangeType = @ChangeType)
              AND (@FromUtc IS NULL OR l.CreatedAtUtc >= @FromUtc)
              AND (@ToUtc IS NULL OR l.CreatedAtUtc <= @ToUtc)
              AND (
                    @OrderNumber IS NULL
                    OR CONVERT(nvarchar(36), l.OrderId) LIKE N'%' + @OrderNumber + N'%'
                    OR l.Description LIKE N'%' + @OrderNumber + N'%')
              AND (
                    @Search IS NULL
                    OR CONVERT(nvarchar(36), l.Id) LIKE N'%' + @Search + N'%'
                    OR l.ChangeType LIKE N'%' + @Search + N'%'
                    OR CONVERT(nvarchar(36), l.OrderId) LIKE N'%' + @Search + N'%'
                    OR l.Description LIKE N'%' + @Search + N'%'
                    OR l.IdempotencyKey LIKE N'%' + @Search + N'%'
                    OR c.Name LIKE N'%' + @Search + N'%'
                    OR c.Code LIKE N'%' + @Search + N'%')
            """;

        var filter = new
        {
            request.CustomerId,
            ChangeType = changeType,
            OrderNumber = orderNumber,
            request.FromUtc,
            request.ToUtc,
            Search = search
        };

        int totalCount = await connection.ExecuteScalarAsync<int>(new CommandDefinition($"SELECT COUNT(*) {baseSql};", filter, cancellationToken: cancellationToken));

        string dataSql =
            $"""
            SELECT
                l.Id,
                l.CustomerId,
                c.Name AS CustomerName,
                l.ChangeType,
                l.Amount,
                l.BalanceBefore,
                l.BalanceAfter,
                l.IdempotencyKey,
                l.OrderId,
                CONVERT(nvarchar(36), l.OrderId) AS OrderNumber,
                l.Description,
                l.CreatedByUserId,
                l.CreatedAtUtc
            {baseSql}
            ORDER BY l.CreatedAtUtc DESC, l.Id DESC
            OFFSET @Offset ROWS
            FETCH NEXT @PageSize ROWS ONLY;
            """;

        List<CustomerCreditLedgerResponse> items =
            (await connection.QueryAsync<CustomerCreditLedgerResponse>(new CommandDefinition(
                dataSql,
                new
                {
                    filter.CustomerId,
                    filter.ChangeType,
                    filter.OrderNumber,
                    filter.FromUtc,
                    filter.ToUtc,
                    filter.Search,
                    Offset = (page - 1) * pageSize,
                    PageSize = pageSize
                }, cancellationToken: cancellationToken))).AsList();

        return new PaginatedResult<CustomerCreditLedgerResponse>(items, page, pageSize, totalCount);
    }
}
