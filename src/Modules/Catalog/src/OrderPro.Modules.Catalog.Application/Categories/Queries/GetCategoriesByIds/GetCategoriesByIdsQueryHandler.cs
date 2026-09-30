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

        await using DbConnection connection = await dbConnectionFactory.OpenConnectionAsync();
        const string sql =
            """
            SELECT
                c.[Id],
                c.[Name],
                p.[Id] AS ParentId,
                p.[Name] AS ParentName
            FROM [catalog].Categories AS c
            LEFT JOIN [catalog].Categories AS p ON p.[Id] = c.[ParentId]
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
                row.ParentId is Guid parentId
                    ? new CategoryParentLookupResponse(parentId, row.ParentName ?? string.Empty)
                    : null));

        return ids
            .Select(id => byId.TryGetValue(id, out CategoryLookupResponse? item)
                ? item
                : new CategoryLookupResponse(id, string.Empty, null))
            .ToArray();
    }

    private sealed record CategoryLookupRow(Guid Id, string Name, Guid? ParentId, string? ParentName);
}
