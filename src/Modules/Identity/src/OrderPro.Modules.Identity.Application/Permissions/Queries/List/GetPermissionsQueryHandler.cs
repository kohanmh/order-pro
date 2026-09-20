using System.Data.Common;
using Dapper;
using OrderPro.BuildingBlocks.Application.Data;
using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.BuildingBlocks.Application.Pagination;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.Identity.Application.Common;

namespace OrderPro.Modules.Identity.Application.Permissions.Queries.List;

internal sealed class GetPermissionsQueryHandler(
    IDbConnectionFactory dbConnectionFactory)
    : IQueryHandler<GetPermissionsQuery, PaginatedResult<PermissionItemResponse>>
{
    public async Task<Result<PaginatedResult<PermissionItemResponse>>> Handle(
        GetPermissionsQuery request,
        CancellationToken cancellationToken)
    {

        int page = request.Page < 1 ? 1 : request.Page;
        int pageSize = request.PageSize < 1 ? 10 : request.PageSize;


        await using DbConnection connection =
            await dbConnectionFactory.OpenConnectionAsync();

        const string countSql =
            $"""
            SELECT COUNT(*)
            FROM {DatabaseObjects.PermissionsTable} p
            WHERE
                @Search IS NULL
                OR p.Name LIKE '%' + @Search + '%'
                OR p.Module LIKE '%' + @Search + '%'
                OR p.Resource LIKE '%' + @Search + '%';
            """;

        int totalCount = await connection.ExecuteScalarAsync<int>(
            countSql,
            new
            {
                Search = request.SearchTerm
            });

        const string dataSql =
            $"""
            SELECT
                p.Id       AS {nameof(PermissionItemResponse.Id)},
                p.Name     AS {nameof(PermissionItemResponse.Name)},
                p.Module   AS {nameof(PermissionItemResponse.Module)},
                p.Resource AS {nameof(PermissionItemResponse.Resource)}
            FROM {DatabaseObjects.PermissionsTable} p
            WHERE
                @Search IS NULL
                OR p.Name LIKE '%' + @Search + '%'
                OR p.Module LIKE '%' + @Search + '%'
                OR p.Resource LIKE '%' + @Search + '%'
            ORDER BY p.Id DESC
            OFFSET @Offset ROWS
            FETCH NEXT @PageSize ROWS ONLY;
            """;

        var parameters = new
        {
            Search = request.SearchTerm,
            Offset = (page - 1) * pageSize,
            pageSize
        };

        List<PermissionItemResponse> items =
            (await connection.QueryAsync<PermissionItemResponse>(
                dataSql,
                parameters))
            .AsList();

        return new PaginatedResult<PermissionItemResponse>(
            items,
            page,
            pageSize,
            totalCount);
    }
}


