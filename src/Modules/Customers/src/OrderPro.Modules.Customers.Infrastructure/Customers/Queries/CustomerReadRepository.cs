using OrderPro.BuildingBlocks.Infrastructure.Data.Queries;
using OrderPro.Modules.Customers.Application.Abstractions.Data;
using OrderPro.BuildingBlocks.Application.Pagination;
using OrderPro.Modules.Customers.Application.Customers.Queries.GetAccessibleCustomers;
using OrderPro.Modules.Customers.Application.Customers.Queries.GetCustomer;
using OrderPro.Modules.Customers.Application.Customers.Queries.GetCustomers;
using OrderPro.Modules.Customers.Application.Customers.Queries.SearchCustomers;

namespace OrderPro.Modules.Customers.Infrastructure.Customers;

internal sealed class CustomerReadRepository(IDapperReadExecutor<CustomersReadModule> executor) : ICustomerReadRepository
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
            "Customers.GetCustomer", sql, new { CustomerId = customerId }, cancellationToken);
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
        Guid userId, CancellationToken cancellationToken)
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
            ORDER BY c.[Name];
            """;

        return executor.QueryAsync<AccessibleCustomerResponse>(
            "Customers.GetAccessibleCustomers", sql, new { UserId = userId }, cancellationToken);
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
            "Customers.GetCustomers", sql, parameters, cancellationToken);

        return new PaginatedResult<CustomerItemResponse>([.. items], filter.Page, filter.PageSize, totalCount);
    }

    public async Task<SearchCustomersResponse> SearchAsync(
        string? search, CustomerSearchCursor? cursor, int limit, bool all, CancellationToken cancellationToken)
    {
        const string sql =
            """
            SELECT
                c.[Id],
                c.[Name],
                c.[CreatedAt]
            FROM [customers].Customers AS c
            WHERE c.[IsActive] = 1
              AND c.[IsDeleted] = 0
              AND (@Search IS NULL OR c.[Code]= @Search OR LOWER(c.[Name]) LIKE N'%' + LOWER(@Search) + N'%')
              AND (
                    @CreatedAt IS NULL
                    OR c.[CreatedAt] < @CreatedAt
                    OR (
                        c.[CreatedAt] = @CreatedAt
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
            Search = search,
            CreatedAt = all ? null : cursor?.CreatedAt,
            Id = all ? null : cursor?.Id,
            Take = all ? 100 : limit + 1
        };
        IReadOnlyList<CustomerSearchRow> rows = await executor.QueryAsync<CustomerSearchRow>(
            "Customers.SearchCustomers", sql, parameters, cancellationToken);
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
}
