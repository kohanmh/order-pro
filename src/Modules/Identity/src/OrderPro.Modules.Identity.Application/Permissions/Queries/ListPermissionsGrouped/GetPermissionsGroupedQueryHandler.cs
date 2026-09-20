using System.Data.Common;
using Dapper;
using OrderPro.BuildingBlocks.Application.Data;
using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.Identity.Application.Common;

namespace OrderPro.Modules.Identity.Application.Permissions.Queries.ListPermissionsGrouped;

internal sealed class GetPermissionsGroupedQueryHandler(
    IDbConnectionFactory dbConnectionFactory)
    : IQueryHandler<
        GetPermissionsGroupedQuery,
        List<PermissionModuleResponse>>
{
    public async Task<Result<List<PermissionModuleResponse>>> Handle(
        GetPermissionsGroupedQuery request,
        CancellationToken cancellationToken)
    {
        await using DbConnection connection =
            await dbConnectionFactory.OpenConnectionAsync();

        const string sql =
            $"""
            SELECT
                p.Module,
                p.Id,
                p.Name,
                p.Resource
            FROM {DatabaseObjects.PermissionsTable} p
            ORDER BY
                p.Module,
                p.Id;
            """;

        List<PermissionQueryItem> permissions =
            (await connection.QueryAsync<PermissionQueryItem>(sql))
            .AsList();

        IReadOnlyList<PermissionModuleResponse> result =
            permissions
                .GroupBy(x => x.Module)
                .Select(group => new PermissionModuleResponse(
                    group.Key,
                    group.Select(x => new PermissionItemResponse(
                        x.Id,
                        x.Name,
                        x.Resource))
                    .ToList()))
                .ToList();

        return result.ToList();
    }

    private sealed record PermissionQueryItem(
        string Module,
        int Id,
        string Name,
        string Resource);
}


