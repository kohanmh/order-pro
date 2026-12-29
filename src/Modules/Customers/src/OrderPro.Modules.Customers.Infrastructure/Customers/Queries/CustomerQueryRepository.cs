using OrderPro.BuildingBlocks.Application.Pagination;
using OrderPro.BuildingBlocks.Application.Data;
using OrderPro.BuildingBlocks.Infrastructure.Data.Queries;
using OrderPro.Modules.Customers.Application.Customers.Queries;
using OrderPro.Modules.Customers.Application.Customers.Queries.Access;
using OrderPro.Modules.Customers.Application.Customers.Queries.GetAccessibleCustomers;
using OrderPro.Modules.Customers.Application.Customers.Queries.GetCustomer;
using OrderPro.Modules.Customers.Application.Customers.Queries.GetCustomerCategories;
using OrderPro.Modules.Customers.Application.Customers.Queries.GetCustomerCreditLedger;
using OrderPro.Modules.Customers.Application.Customers.Queries.GetCustomers;
using OrderPro.Modules.Customers.Application.Customers.Queries.GetCustomersByIds;
using OrderPro.Modules.Customers.Application.Customers.Queries.GetIntelligenceCustomers;
using OrderPro.Modules.Customers.Application.Customers.Queries.SearchCustomers;
using OrderPro.Modules.Customers.Infrastructure.Database.Queries;

namespace OrderPro.Modules.Customers.Infrastructure.Customers;

internal sealed class CustomerQueryRepository(IDapperQueryExecutor<CustomersQueryModule> executor) : ICustomerQueryRepository
{
    public async Task<CustomerResponse?> GetByIdAsync(Guid customerId, CancellationToken cancellationToken)
    {
        const string sql =
            """
            SELECT
                c.Id,
                c.Code,
                c.Name,
                c.FirstName,
                c.LastName,
                c.NationalCode,
                c.EconomicCode,
                c.RegistrationNumber,
                c.Phone,
                c.Address,
                c.PostalCode,
                c.OutSourceID,
                c.OutSourceStatusID,
                c.OutSourceCompanyID,
                c.CreditLimit,
                c.CurrentCredit,
                c.IsActive,
                c.CreatedAt,
                c.RowVersion
            FROM [customers].Customers AS c
            WHERE c.Id = @CustomerId;
            """;

        CustomerDetailsRow? row = await executor.QuerySingleOrDefaultAsync<CustomerDetailsRow>(
            QueryConsistency.Strong, "Customers.GetCustomer", sql, new { CustomerId = customerId }, cancellationToken);
        if (row is null)
        {
            return null;
        }

        return new CustomerResponse(
            row.Id,
            row.Code,
            row.Name,
            row.FirstName,
            row.LastName,
            row.NationalCode,
            row.EconomicCode,
            row.RegistrationNumber,
            row.Phone,
            row.Address,
            row.PostalCode,
            row.OutSourceID,
            row.OutSourceStatusID,
            row.OutSourceCompanyID,
            row.CreditLimit,
            row.CurrentCredit,
            row.CreditLimit - row.CurrentCredit,
            row.IsActive,
            row.CreatedAt,
            Convert.ToBase64String(row.RowVersion));
    }

    public Task<IReadOnlyList<AccessibleCustomerResponse>> GetAccessibleAsync(
        Guid userId, string? search, CancellationToken cancellationToken)
    {
        const string sql =
            $"""
            SELECT
                c.[Id] AS {nameof(AccessibleCustomerResponse.Id)},
                c.[Name] AS {nameof(AccessibleCustomerResponse.Name)},
                c.[Code] AS {nameof(AccessibleCustomerResponse.Code)}
            FROM [customers].Customers AS c
            WHERE c.[IsActive] = 1
              AND c.[IsDeleted] = 0
              AND EXISTS (
                    SELECT 1
                    FROM [customers].CustomerMemberships AS m
                    WHERE m.[CustomerId] = c.[Id] AND m.[UserId] = @UserId)
              AND (@Search IS NULL OR CONVERT(nvarchar(36), c.[Id]) LIKE N'%' + @Search + N'%'
                   OR LOWER(c.[Name]) LIKE N'%' + LOWER(@Search) + N'%'
                   OR LOWER(c.[Code]) LIKE N'%' + LOWER(@Search) + N'%')
            ORDER BY c.[Name];
            """;

        return executor.QueryAsync<AccessibleCustomerResponse>(
            QueryConsistency.Strong, "Customers.GetAccessibleCustomers", sql, new { UserId = userId , Search = search }, cancellationToken);
    }

    public async Task<PaginatedResult<CustomerItemResponse>> GetPageAsync(
        CustomerPageFilter filter, CancellationToken cancellationToken)
    {
        const string baseSql =
            """
            FROM [customers].Customers AS c
            WHERE (@IncludeDeleted = 1 OR c.IsDeleted = 0)
            AND (@IsActive IS NULL OR c.IsActive = @IsActive)
            AND (
                @Search IS NULL
                OR @Search = ''
                OR LOWER(c.Name) LIKE '%' + LOWER(@Search) + '%'
                OR LOWER(c.Code) LIKE '%' + LOWER(@Search) + '%'
                OR LOWER(c.FirstName) LIKE '%' + LOWER(@Search) + '%'
                OR LOWER(c.LastName) LIKE '%' + LOWER(@Search) + '%'
                OR c.NationalCode = @Search
                OR c.EconomicCode = @Search
                OR c.Code = @Search
            )
            AND (
                @CustomerCategoryId IS NULL
                OR EXISTS (
                    SELECT 1
                    FROM [customers].CustomerCategoryMemberships AS m
                    WHERE m.CustomerId = c.Id AND m.CategoryId = @CustomerCategoryId)
            )
            AND (
                (@VendorId IS NULL AND @VendorBranchId IS NULL)
                OR EXISTS (
                    SELECT 1
                    FROM [customers].Stores AS s
                    INNER JOIN [customers].StoreVendorBranches AS svb ON svb.StoreId = s.Id
                    WHERE s.CustomerId = c.Id
                      AND (@VendorId IS NULL OR svb.VendorId = @VendorId)
                      AND (@VendorBranchId IS NULL OR svb.VendorBranchId = @VendorBranchId))
            )
            """;

        const string sql =
            $"""
            SELECT COUNT(*) {baseSql};

            SELECT
                c.Id AS {nameof(CustomerItemResponse.Id)},
                c.Code AS {nameof(CustomerItemResponse.Code)},
                c.Name AS {nameof(CustomerItemResponse.Name)}
            {baseSql}
            ORDER BY
                CASE WHEN @SortDesc = 0 AND @SortKey = 'name' THEN c.[Name] END ASC,
                CASE WHEN @SortDesc = 1 AND @SortKey = 'name' THEN c.[Name] END DESC,
                CASE WHEN @SortDesc = 0 AND @SortKey = 'createdAt' THEN c.[CreatedAt] END ASC,
                CASE WHEN @SortDesc = 1 AND @SortKey = 'createdAt' THEN c.[CreatedAt] END DESC,
                CASE WHEN @SortDesc = 0 THEN c.[Id] END ASC,
                CASE WHEN @SortDesc = 1 THEN c.[Id] END DESC
            OFFSET @Offset ROWS
            FETCH NEXT @PageSize ROWS ONLY;
            """;

        var parameters = new
        {
            filter.Search,
            filter.IsActive,
            filter.CustomerCategoryId,
            filter.VendorId,
            filter.VendorBranchId,
            IncludeDeleted = filter.IncludeDeleted ? 1 : 0,
            filter.SortKey,
            SortDesc = filter.SortDescending,
            Offset = ((long)filter.Page - 1) * filter.PageSize,
            filter.PageSize
        };
        (int totalCount, IReadOnlyList<CustomerItemResponse> items) = await executor.QueryPageAsync<CustomerItemResponse>(
            QueryConsistency.Eventual, "Customers.GetCustomers", sql, parameters, cancellationToken);

        return new PaginatedResult<CustomerItemResponse>([.. items], filter.Page, filter.PageSize, totalCount);
    }

    public async Task<SearchCustomersResponse> SearchAsync(
        CustomerSearchScope scope, string? search, CustomerSearchCursor? cursor, int limit, bool all, CancellationToken cancellationToken)
    {
        const string sql =
            $"""
            SELECT
                c.[Id],
                c.[Name],
                c.[CreatedAt]
            FROM [customers].Customers AS c
            WHERE c.[IsActive] = 1
              AND c.[IsDeleted] = 0
              AND {CustomerSearchAccessSql.CustomerVisibility}
              AND (@Search IS NULL OR c.[Code]= @Search OR LOWER(c.[Name]) LIKE N'%' + LOWER(@Search) + N'%')
              AND (
                    @CreatedAt IS NULL
                    OR c.[CreatedAt] < CONVERT(datetime2(7), @CreatedAt, 126)
                    OR (
                        c.[CreatedAt] = CONVERT(datetime2(7), @CreatedAt, 126)
                        AND c.[Id] < @Id
                    )
                  )
            ORDER BY
                c.[CreatedAt] DESC,
                c.[Id] DESC
            OFFSET 0 ROWS
            FETCH NEXT @Take ROWS ONLY;
            """;

        var parameters = new
        {
            scope.UserId,
            scope.CanReadDirectory,
            scope.DelegatedCustomerId,
            scope.DelegatedStoreId,
            Search = search,
            CreatedAt = CustomerCursorTimestamp.ToParameter(all ? null : cursor?.CreatedAt),
            Id = all ? null : cursor?.Id,
            Take = all ? 100 : limit + 1
        };
        IReadOnlyList<CustomerSearchRow> rows = await executor.QueryAsync<CustomerSearchRow>(
            QueryConsistency.Strong, "Customers.SearchCustomers", sql, parameters, cancellationToken);
        List<CustomerSearchRow> items = [.. rows];

        if (all)
        {
            return new SearchCustomersResponse(items.Select(Map).ToList(), null, false);
        }

        bool hasNextPage = items.Count > limit;
        if (hasNextPage)
        {
            items.RemoveAt(items.Count - 1);
        }

        CustomerSearchRow? last = items.LastOrDefault();
        string? nextCursor = hasNextPage && last is not null
            ? new CustomerSearchCursor(last.CreatedAt, last.Id).Encode()
            : null;

        return new SearchCustomersResponse(items.Select(Map).ToList(), nextCursor, hasNextPage);
    }

    private static SearchCustomerResponse Map(CustomerSearchRow row) => new(row.Id, row.Name);


    private sealed record CustomerSearchRow(Guid Id, string Name, DateTime CreatedAt);

    private sealed record CustomerDetailsRow(
        Guid Id,
        string Code,
        string Name,
        string FirstName,
        string LastName,
        string NationalCode,
        string EconomicCode,
        string RegistrationNumber,
        string Phone,
        string Address,
        string PostalCode,
        string OutSourceID,
        string OutSourceStatusID,
        int? OutSourceCompanyID,
        decimal CreditLimit,
        decimal CurrentCredit,
        bool IsActive,
        DateTime CreatedAt,
        byte[] RowVersion);

    public Task<IReadOnlyList<CustomerNameResponse>> GetCustomersByIdsAsync(
        IReadOnlyList<Guid> ids, CancellationToken cancellationToken, CustomerSearchScope? scope = null)
    {
        const string sql =
            $"""
            SELECT c.Id, c.Name
            FROM [customers].Customers AS c
            WHERE c.Id IN @Ids AND {CustomerSearchAccessSql.CustomerVisibility};
            """;

        var parameters = new { Ids = ids, CanReadDirectory = scope?.CanReadDirectory ?? true,
            scope?.UserId, scope?.DelegatedCustomerId, scope?.DelegatedStoreId };
        return scope is null
            ? executor.QueryAsync<CustomerNameResponse>(QueryConsistency.Eventual, "Customers.GetCustomersByIds", sql, parameters, cancellationToken)
            : executor.QueryAsync<CustomerNameResponse>(QueryConsistency.Strong, "Customers.GetCustomersByIds", sql, parameters, cancellationToken);
    }

    public Task<IReadOnlyList<IntelligenceCustomerResponse>> GetIntelligenceCustomersAsync(string? search, CancellationToken cancellationToken)
    {
        const string sql =
            """
            SELECT TOP (1000)
                c.Id,
                c.Code,
                c.Name,
                c.IsActive,
                (SELECT COUNT(*) FROM [customers].Stores AS s WHERE s.CustomerId = c.Id AND s.IsActive = 1) AS StoreCount
            FROM [customers].Customers AS c
            WHERE (@Search IS NULL OR CONVERT(nvarchar(36), c.Id) LIKE N'%' + @Search + N'%'
                   OR LOWER(c.Code) LIKE N'%' + LOWER(@Search) + N'%'
                   OR LOWER(c.Name) LIKE N'%' + LOWER(@Search) + N'%')
            ORDER BY c.Name;
            """;

        return executor.QueryAsync<IntelligenceCustomerResponse>(QueryConsistency.Eventual, "Customers.GetIntelligenceCustomers", sql, new { Search = search }, cancellationToken);
    }

    public Task<IntelligenceCustomerResponse?> GetIntelligenceCustomerAsync(Guid customerId, CancellationToken cancellationToken)
    {
        const string sql =
            """
            SELECT
                c.Id,
                c.Code,
                c.Name,
                c.IsActive,
                (SELECT COUNT(*) FROM [customers].Stores AS s WHERE s.CustomerId = c.Id AND s.IsActive = 1) AS StoreCount
            FROM [customers].Customers AS c
            WHERE c.Id = @CustomerId;
            """;

        return executor.QuerySingleOrDefaultAsync<IntelligenceCustomerResponse>(QueryConsistency.Eventual, "Customers.GetIntelligenceCustomer", sql, new { CustomerId = customerId }, cancellationToken);
    }

    public Task<bool> CustomerExistsAsync(Guid customerId, CancellationToken cancellationToken)
    {
        const string sql =
            """
            SELECT CAST(CASE WHEN EXISTS (
                SELECT 1 FROM [customers].Customers WHERE Id = @CustomerId
            ) THEN 1 ELSE 0 END AS bit);
            """;

        return executor.ExecuteScalarAsync<bool>(QueryConsistency.Strong, "Customers.CustomerExists", sql, new { CustomerId = customerId }, cancellationToken);
    }

    public Task<IReadOnlyList<CustomerCategoryResponse>> GetAssignedCustomerCategoriesAsync(Guid customerId, string? search, CancellationToken cancellationToken)
    {
        const string sql =
            """
            SELECT
                cc.[Id],
                cc.[Name],
                cc.[Color]
            FROM [customers].CustomerCategoryMemberships AS m
            INNER JOIN [customers].CustomerCategories AS cc ON cc.Id = m.CategoryId
            WHERE m.CustomerId = @CustomerId AND cc.[IsActive]=1
              AND (@Search IS NULL OR CONVERT(nvarchar(36), cc.[Id]) LIKE N'%' + @Search + N'%'
                   OR LOWER(cc.[Name]) LIKE N'%' + LOWER(@Search) + N'%'
                   OR LOWER(cc.[Color]) LIKE N'%' + LOWER(@Search) + N'%')
            ORDER BY cc.[Name] ASC, cc.[Id] ASC;
            """;

        return executor.QueryAsync<CustomerCategoryResponse>(QueryConsistency.Strong, "Customers.GetAssignedCustomerCategories", sql, new { CustomerId = customerId , Search = search }, cancellationToken);
    }

    public Task<(int TotalCount, IReadOnlyList<CustomerCreditLedgerResponse> Items)> GetCustomerCreditLedgerPageAsync(Guid? customerId, string? changeType, string? orderNumber, DateTime? fromUtc, DateTime? toUtc, string? search, int page, int pageSize, CancellationToken cancellationToken)
    {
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
              AND (@Search IS NULL OR CONVERT(nvarchar(36), l.Id) LIKE N'%' + @Search + N'%'
                   OR l.ChangeType LIKE N'%' + @Search + N'%'
                   OR CONVERT(nvarchar(36), l.OrderId) LIKE N'%' + @Search + N'%'
                   OR l.Description LIKE N'%' + @Search + N'%'
                   OR l.IdempotencyKey LIKE N'%' + @Search + N'%'
                   OR c.Name LIKE N'%' + @Search + N'%'
                   OR c.Code LIKE N'%' + @Search + N'%')
            """;

        const string dataSql =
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

        var parameters = new { CustomerId = customerId, ChangeType = changeType, OrderNumber = orderNumber, FromUtc = fromUtc, ToUtc = toUtc, Search = search, Offset = (page - 1L) * pageSize, PageSize = pageSize };
        const string sql = $"SELECT COUNT(*) {baseSql};{dataSql}";
        return executor.QueryPageAsync<CustomerCreditLedgerResponse>(QueryConsistency.Strong, "Customers.GetCustomerCreditLedgerPage", sql, parameters, cancellationToken);
    }

    public Task<bool> CustomerExistsForCreditLedgerAsync(Guid customerId, CancellationToken cancellationToken)
    {
        const string sql =
            """
            SELECT CASE WHEN EXISTS (
                SELECT 1 FROM [customers].Customers
                WHERE Id = @CustomerId AND IsDeleted = 0) THEN 1 ELSE 0 END;
            """;

        return executor.ExecuteScalarAsync<bool>(QueryConsistency.Strong, "Customers.CustomerExistsForCreditLedger", sql, new { CustomerId = customerId }, cancellationToken);
    }
    public Task<IReadOnlyList<Guid>> SearchCustomerIdsAsync(string term, CancellationToken cancellationToken)
    {
        const string sql =
            """
            SELECT TOP (200) c.[Id]
            FROM [customers].Customers AS c
            WHERE
                LOWER(c.[Name]) LIKE N'%' + LOWER(@Search) + N'%'
                OR LOWER(c.[Code]) LIKE N'%' + LOWER(@Search) + N'%'
                OR CONVERT(nvarchar(36), c.[Id]) LIKE N'%' + @Search + N'%'
            ORDER BY c.[Name] ASC, c.[Id] ASC;
            """;
        return executor.QueryAsync<Guid>(QueryConsistency.Eventual, "Customers.SearchCustomerIds", sql,
            new { Search = term }, cancellationToken);
    }
}
