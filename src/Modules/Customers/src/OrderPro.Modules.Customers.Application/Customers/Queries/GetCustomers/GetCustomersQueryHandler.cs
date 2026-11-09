using System.Data.Common;
using Dapper;
using OrderPro.BuildingBlocks.Application.Data;
using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.BuildingBlocks.Application.Pagination;
using OrderPro.BuildingBlocks.Domain;

namespace OrderPro.Modules.Customers.Application.Customers.Queries.GetCustomers;

internal sealed class GetCustomersQueryHandler(IDbConnectionFactory dbConnectionFactory)
    : IQueryHandler<GetCustomersQuery, PaginatedResult<CustomerItemResponse>>
{
    public async Task<Result<PaginatedResult<CustomerItemResponse>>> Handle(
        GetCustomersQuery request,
        CancellationToken cancellationToken)
    {
        int page = request.Page < 1 ? 1 : request.Page;
        int pageSize = request.PageSize switch
        {
            < 1 => 10,
            > 100 => 100,
            _ => request.PageSize
        };
        string term = (request.SearchTerm ?? string.Empty).Trim();
        if (term.Length > 100)
        {
            term = term[..100];
        }

        await using DbConnection connection = await dbConnectionFactory.OpenConnectionAsync();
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

        var filter = new
        {
            Search = term,
            request.IsActive,
            request.CustomerCategoryId,
            request.VendorId,
            request.VendorBranchId,
            IncludeDeleted = request.IncludeDeleted ? 1 : 0
        };

        string countSql = $"SELECT COUNT(*) {baseSql};";
        int totalCount = await connection.ExecuteScalarAsync<int>(countSql, filter);

        string dataSql =
            $"""
            SELECT
                c.Id,
                c.Code,
                c.Name
                --c.FirstName,
                --c.LastName,
                --c.NationalCode,
                --c.EconomicCode,
                --c.RegistrationNumber,
                --c.Phone,
                --c.Address,
                --c.PostalCode,
                --c.OutSourceID,
                --c.OutSourceStatusID,
                --c.OutSourceCompanyID,
                --c.CreditLimit,
                --c.CurrentCredit,
                --c.IsActive,
                --c.IsDeleted,
                --c.CreatedAt,
                --c.RowVersion
            {baseSql}
            ORDER BY c.Name ASC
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
            filter.IncludeDeleted,
            Offset = (page - 1) * pageSize,
            PageSize = pageSize
        };
        List<CustomerRow> rows = (await connection.QueryAsync<CustomerRow>(dataSql, parameters)).AsList();
       

        var items = rows.Select(x =>
        {
            

            return new CustomerItemResponse(
                x.Id,
                x.Code,
                x.Name);
        }).ToList();

        return new PaginatedResult<CustomerItemResponse>(items, page, pageSize, totalCount);
    }

    private sealed record CustomerRow(
        Guid Id,
        string Code,
        string Name
        );

    private sealed record MembershipRow(Guid CustomerId, Guid Id, string Name, string Color);

    private sealed record StoreCountRow(Guid CustomerId, int StoreCount);
}
