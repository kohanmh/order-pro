using System.Data.Common;
using Dapper;
using OrderPro.BuildingBlocks.Application.Data;
using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.BuildingBlocks.Application.Pagination;
using OrderPro.BuildingBlocks.Domain;

namespace OrderPro.Modules.Customers.Application.Stores.Queries.GetStores;

internal sealed class GetStoresQueryHandler(IDbConnectionFactory dbConnectionFactory)
    : IQueryHandler<GetStoresQuery, PaginatedResult<StoreItemResponse>>
{
    public async Task<Result<PaginatedResult<StoreItemResponse>>> Handle(
        GetStoresQuery request,
        CancellationToken cancellationToken)
    {
        (int page, int pageSize, string term) = PagingNormalizer.Normalize(request.Page, request.PageSize, request.SearchTerm);

        await using DbConnection connection = await dbConnectionFactory.OpenConnectionAsync(cancellationToken);

        const string baseSql =
            """
            FROM [customers].Stores AS s
            INNER JOIN [customers].Customers AS c ON s.CustomerId = c.Id
            WHERE c.IsDeleted = 0
                AND (@CustomerId IS NULL OR s.CustomerId = @CustomerId)
                AND (
                    @Search IS NULL
                    OR @Search = N''
                    OR s.Name  LIKE N'%' + @Search + N'%'
                    OR s.Code  LIKE N'%' + @Search + N'%'
                    OR s.Phone LIKE N'%' + @Search + N'%'
                    OR c.Name  LIKE N'%' + @Search + N'%'
                    OR CONVERT(nvarchar(36), s.Id) LIKE N'%' + @Search + N'%'
                )
            """;
        var parameters = new StoreQueryParameters(
            CustomerId: request.CustomerId,
            Search: term,
            Offset: (page - 1) * pageSize,
            PageSize: pageSize);

        string countSql = $"SELECT COUNT(*) {baseSql};";

        int totalCount = await connection.ExecuteScalarAsync<int>(new CommandDefinition(countSql, parameters, cancellationToken: cancellationToken));

        string dataSql =
            $"""
            SELECT
                s.Id AS Id,
                s.CustomerId AS CustomerId,
                c.Name AS CustomerName,
                s.Name AS Name,
                s.Code AS Code,
                s.Phone AS Phone,
                s.IsActive AS IsActive
            {baseSql}
            ORDER BY s.Name ASC, s.Id ASC
            OFFSET @Offset ROWS
            FETCH NEXT @PageSize ROWS ONLY;
            """;



        List<StoreItemResponse> items =
            (await connection.QueryAsync<StoreItemResponse>(new CommandDefinition(dataSql, parameters, cancellationToken: cancellationToken))).AsList();

        return new PaginatedResult<StoreItemResponse>(items, page, pageSize, totalCount);
    }
}

internal sealed record StoreQueryParameters(
    Guid? CustomerId,
    string Search,
    int Offset,
    int PageSize);
