using OrderPro.Modules.Customers.Domain.Customers;
using OrderPro.BuildingBlocks.Application.Pagination;

namespace OrderPro.Modules.Customers.Application.Customers.Queries.GetCustomers;

internal sealed class GetCustomersQueryHandler(IDbConnectionFactory dbConnectionFactory)
    : IQueryHandler<GetCustomersQuery, PaginatedResult<CustomerItemResponse>>
{
    public async Task<Result<PaginatedResult<CustomerItemResponse>>> Handle(
        GetCustomersQuery request,
        CancellationToken cancellationToken)
    {
        (int page, int pageSize, string term) = PagingNormalizer.Normalize(request.Page, request.PageSize, request.SearchTerm);
        string name = request.Name.Trim();
        string code = request.Code.Trim();

        Result<(string SortKey, bool SortDescending)> sort = ResolveSort(request.SortBy, request.SortDirection);

        if (sort.IsFailure)
        {
            return Result.Failure<PaginatedResult<CustomerItemResponse>>(sort.Error);
        }

        await using DbConnection connection = await dbConnectionFactory.OpenConnectionAsync(cancellationToken);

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
                OR LOWER(c.Code) LIKE '%' + LOWER(@Search) + '%'
            )
            AND (
                @Name IS NULL
                OR @Name = ''
                OR LOWER(c.Name) LIKE '%' + LOWER(@Name) + '%'
                OR LOWER(c.FirstName) LIKE '%' + LOWER(@Name) + '%'
                OR LOWER(c.LastName) LIKE '%' + LOWER(@Name) + '%'
            )
            AND (
                @Code IS NULL
                OR @Code = ''
                OR LOWER(c.Code) LIKE '%' + LOWER(@Code) + '%'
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

        var filter = new
        {
            Search = term,
            Name = name,
            Code = code,
            request.IsActive,
            request.CustomerCategoryId,
            request.VendorId,
            request.VendorBranchId,
            IncludeDeleted = request.IncludeDeleted ? 1 : 0
        };

        string countSql = $"SELECT COUNT(*) {baseSql};";

        int totalCount = await connection.ExecuteScalarAsync<int>(new CommandDefinition(countSql, filter, cancellationToken: cancellationToken));

        string dataSql =
            $"""
            SELECT
                c.Id AS {nameof(CustomerRow.Id)},
                c.Code AS {nameof(CustomerRow.Code)},
                c.Name AS {nameof(CustomerRow.Name)}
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

        (string SortKey, bool SortDescending) = sort.Value;

        var parameters = new
        {
            filter.Search,
            filter.Name,
            filter.Code,
            filter.IsActive,
            filter.CustomerCategoryId,
            filter.VendorId,
            filter.VendorBranchId,
            filter.IncludeDeleted,
            SortKey,
            SortDesc = SortDescending,
            Offset = (page - 1) * pageSize,
            PageSize = pageSize
        };
        List<CustomerRow> rows = (await connection.QueryAsync<CustomerRow>(
            new CommandDefinition(dataSql, parameters, cancellationToken: cancellationToken))).AsList();

        var items = rows.Select(x => new CustomerItemResponse(x.Id, x.Code, x.Name)).ToList();

        return new PaginatedResult<CustomerItemResponse>(items, page, pageSize, totalCount);
    }

    /// <summary>
    /// Empty sortBy → CreatedAt descending (newest first). Non-empty sortDirection is always
    /// validated; invalid values fail even when sortBy is omitted. Supported sortBy: name.
    /// </summary>
    internal static Result<(string SortKey, bool SortDescending)> ResolveSort(string? sortBy, string? sortDirection)
    {
        string direction = (sortDirection ?? string.Empty).Trim();
        bool? descending = null;
        if (direction.Length > 0)
        {
            descending = direction.ToUpperInvariant() switch
            {
                "ASC" => false,
                "DESC" => true,
                _ => null
            };
            if (descending is null)
            {
                return Result.Failure<(string, bool)>(CustomerErrors.InvalidSortDirection);
            }
        }

        string key = (sortBy ?? string.Empty).Trim();
        if (key.Length == 0)
        {
            return ("createdAt", descending ?? true);
        }

        string? resolvedKey = key.ToUpperInvariant() switch
        {
            "NAME" => "name",
            _ => null
        };
        if (resolvedKey is null)
        {
            return Result.Failure<(string, bool)>(CustomerErrors.InvalidSortField);
        }

        return (resolvedKey, descending ?? false);
    }

    private sealed record CustomerRow(Guid Id, string Code, string Name);
}
