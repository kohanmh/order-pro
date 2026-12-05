using System.Data.Common;
using Dapper;
using OrderPro.BuildingBlocks.Application.Data;
using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.BuildingBlocks.Domain;

namespace OrderPro.Modules.Catalog.Application.Categories.Queries.GetCategoriesByIds;

internal sealed class GetCategoriesByIdsQueryHandler(IDbConnectionFactory dbConnectionFactory)
    : IQueryHandler<GetCategoriesByIdsQuery, IReadOnlyList<CategoryLookupResponse>>
{
    public async Task<Result<IReadOnlyList<CategoryLookupResponse>>> Handle(
        GetCategoriesByIdsQuery request,
        CancellationToken cancellationToken)
    {
        Guid[] ids = request.Ids.Where(id => id != Guid.Empty).Distinct().ToArray();
        if (ids.Length == 0)
        {
            return Array.Empty<CategoryLookupResponse>();
        }

        await using DbConnection connection = await dbConnectionFactory.OpenConnectionAsync(cancellationToken);
        const string sql =
            """
            SELECT
                c.[Id],
                c.[Name],
                CASE
                    WHEN p.[Id] IS NULL
                        OR p.[Id] = CONVERT(uniqueidentifier, '00000000-0000-0000-0000-000000000000')
                    THEN NULL
                    ELSE p.[Id]
                END AS ParentId,
                p.[Name] AS ParentName,
                CASE
                    WHEN gp.[Id] IS NULL
                        OR gp.[Id] = CONVERT(uniqueidentifier, '00000000-0000-0000-0000-000000000000')
                    THEN NULL
                    ELSE gp.[Id]
                END AS GrandparentId,
                gp.[Name] AS GrandparentName
            FROM [catalog].Categories AS c
            LEFT JOIN [catalog].Categories AS p ON p.[Id] = c.[ParentId]
            LEFT JOIN [catalog].Categories AS gp ON gp.[Id] = p.[ParentId]
            WHERE c.[Id] IN @Ids;
            """;

        List<CategoryLookupRow> rows = (await connection.QueryAsync<CategoryLookupRow>(
            new CommandDefinition(sql, new { Ids = ids }, cancellationToken: cancellationToken)))
            .AsList();

        var byId = rows.ToDictionary(
            row => row.Id,
            row => new CategoryLookupResponse(
                row.Id,
                row.Name,
                MapParent(row.ParentId, row.ParentName, row.GrandparentId, row.GrandparentName)));

        return ids
            .Select(id => byId.TryGetValue(id, out CategoryLookupResponse? item)
                ? item
                : new CategoryLookupResponse(id, string.Empty, null))
            .ToArray();
    }

    private static CategoryParentLookupResponse? MapParent(
        Guid? parentId,
        string? parentName,
        Guid? grandparentId,
        string? grandparentName)
    {
        if (parentId is not Guid id || id == Guid.Empty)
        {
            return null;
        }

        CategoryParentLookupResponse? grandparent =
            grandparentId is Guid gp && gp != Guid.Empty
                ? new CategoryParentLookupResponse(gp, grandparentName ?? string.Empty)
                : null;

        return new CategoryParentLookupResponse(id, parentName ?? string.Empty, grandparent);
    }

    private sealed record CategoryLookupRow(
        Guid Id,
        string Name,
        Guid? ParentId,
        string? ParentName,
        Guid? GrandparentId,
        string? GrandparentName);
}
