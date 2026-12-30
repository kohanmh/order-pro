using System.Text;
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

        // Optional predicates stay out of the SQL when unused. A cached plan for
        // "@VendorId IS NULL OR EXISTS (...)" scanned ~1.4M customers and took ~20s.
        var baseSql = new StringBuilder(
            """
            FROM [customers].Customers AS c
            WHERE (@IncludeDeleted = 1 OR c.IsDeleted = 0)
            AND (@IsActive IS NULL OR c.IsActive = @IsActive)
            """);

        if (term.Length > 0)
        {
            baseSql.Append(
                """

                AND (
                    LOWER(c.Name) LIKE '%' + LOWER(@Search) + '%'
                    OR LOWER(c.FirstName) LIKE '%' + LOWER(@Search) + '%'
                    OR LOWER(c.LastName) LIKE '%' + LOWER(@Search) + '%'
                    OR c.NationalCode = @Search
                    OR c.EconomicCode = @Search
                    OR LOWER(c.Code) LIKE '%' + LOWER(@Search) + '%'
                )
                """);
        }

        if (name.Length > 0)
        {
            baseSql.Append(
                """

                AND (
                    LOWER(c.Name) LIKE '%' + LOWER(@Name) + '%'
                    OR LOWER(c.FirstName) LIKE '%' + LOWER(@Name) + '%'
                    OR LOWER(c.LastName) LIKE '%' + LOWER(@Name) + '%'
                    OR c.NationalCode = @Name
                )
                """);
        }

        if (code.Length > 0)
        {
            baseSql.Append(
                """

                AND LOWER(c.Code) LIKE '%' + LOWER(@Code) + '%'
                """);
        }

        if (request.CustomerCategoryId is not null)
        {
            baseSql.Append(
                """

                AND EXISTS (
                    SELECT 1
                    FROM [customers].CustomerCategoryMemberships AS m
                    WHERE m.CustomerId = c.Id AND m.CategoryId = @CustomerCategoryId)
                """);
        }

        if (request.VendorId is not null || request.VendorBranchId is not null)
        {
            baseSql.Append(
                """

                AND c.Id IN (
                    SELECT s.CustomerId
                    FROM [customers].StoreVendorBranches AS svb
                    INNER JOIN [customers].Stores AS s ON s.Id = svb.StoreId
                    WHERE
                """);
            if (request.VendorId is not null && request.VendorBranchId is not null)
            {
                baseSql.Append(" svb.VendorId = @VendorId AND svb.VendorBranchId = @VendorBranchId");
            }
            else if (request.VendorId is not null)
            {
                baseSql.Append(" svb.VendorId = @VendorId");
            }
            else
            {
                baseSql.Append(" svb.VendorBranchId = @VendorBranchId");
            }

            baseSql.Append(')');
        }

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

        string fromWhere = baseSql.ToString();
        // SQL fragments are constants; filter values stay Dapper parameters.
#pragma warning disable S2077
        string countSql = string.Concat("SELECT COUNT(*) ", fromWhere, ";");

        int totalCount = await connection.ExecuteScalarAsync<int>(new CommandDefinition(countSql, filter, cancellationToken: cancellationToken));

        string dataSql = string.Concat(
            $"""
            SELECT
                c.Id AS Id,
                c.Code AS Code,
                c.Name AS Name,
                ISNULL(c.NationalCode, '') AS NationalCode

            """,
            fromWhere,
            """

            ORDER BY
                CASE WHEN @SortDesc = 0 AND @SortKey = 'name' THEN c.[Name] END ASC,
                CASE WHEN @SortDesc = 1 AND @SortKey = 'name' THEN c.[Name] END DESC,
                CASE WHEN @SortDesc = 0 AND @SortKey = 'createdAt' THEN c.[CreatedAt] END ASC,
                CASE WHEN @SortDesc = 1 AND @SortKey = 'createdAt' THEN c.[CreatedAt] END DESC,
                CASE WHEN @SortDesc = 0 THEN c.[Id] END ASC,
                CASE WHEN @SortDesc = 1 THEN c.[Id] END DESC
            OFFSET @Offset ROWS
            FETCH NEXT @PageSize ROWS ONLY;
            """);
#pragma warning restore S2077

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
#pragma warning disable S2077
        List<CustomerRow> rows = (await connection.QueryAsync<CustomerRow>(
            new CommandDefinition(dataSql, parameters, cancellationToken: cancellationToken))).AsList();
#pragma warning restore S2077

        Dictionary<Guid, List<CustomerListCategoryResponse>> categoriesByCustomer =
            await LoadCategoriesAsync(connection, rows, cancellationToken);

        var items = rows
            .Select(x => new CustomerItemResponse(
                x.Id,
                x.Code,
                x.Name,
                x.NationalCode,
                categoriesByCustomer.TryGetValue(x.Id, out List<CustomerListCategoryResponse>? categories)
                    ? categories
                    : []))
            .ToList();

        return new PaginatedResult<CustomerItemResponse>(items, page, pageSize, totalCount);
    }

    private static async Task<Dictionary<Guid, List<CustomerListCategoryResponse>>> LoadCategoriesAsync(
        DbConnection connection,
        List<CustomerRow> rows,
        CancellationToken cancellationToken)
    {
        var categoriesByCustomer = new Dictionary<Guid, List<CustomerListCategoryResponse>>();
        if (rows.Count == 0)
        {
            return categoriesByCustomer;
        }

        Guid[] customerIds = [.. rows.Select(x => x.Id)];
        const string categorySql =
            """
            SELECT
                m.CustomerId AS CustomerId,
                cc.Id AS Id,
                cc.Name AS Name,
                cc.Color AS Color
            FROM [customers].CustomerCategoryMemberships AS m
            INNER JOIN [customers].CustomerCategories AS cc ON cc.Id = m.CategoryId
            WHERE m.CustomerId IN @CustomerIds
              AND cc.IsActive = 1
            ORDER BY cc.Name ASC, cc.Id ASC;
            """;

        IEnumerable<CategoryMembershipRow> memberships =
            await connection.QueryAsync<CategoryMembershipRow>(
                new CommandDefinition(
                    categorySql,
                    new { CustomerIds = customerIds },
                    cancellationToken: cancellationToken));

        foreach (CategoryMembershipRow membership in memberships)
        {
            if (!categoriesByCustomer.TryGetValue(membership.CustomerId, out List<CustomerListCategoryResponse>? list))
            {
                list = [];
                categoriesByCustomer[membership.CustomerId] = list;
            }

            list.Add(new CustomerListCategoryResponse(membership.Id, membership.Name, membership.Color));
        }

        return categoriesByCustomer;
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

    private sealed record CustomerRow(Guid Id, string Code, string Name, string NationalCode);

    private sealed record CategoryMembershipRow(Guid CustomerId, Guid Id, string Name, string Color);
}
