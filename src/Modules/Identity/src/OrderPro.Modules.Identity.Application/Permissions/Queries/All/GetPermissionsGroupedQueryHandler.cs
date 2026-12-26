using System.Data.Common;
using System.Globalization;
using Dapper;
using OrderPro.BuildingBlocks.Application.Data;
using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.BuildingBlocks.Application.Pagination;
using OrderPro.BuildingBlocks.Domain;

namespace OrderPro.Modules.Identity.Application.Permissions.Queries.All;

internal sealed class GetPermissionsGroupedQueryHandler(IDbConnectionFactory dbConnectionFactory)
    : IQueryHandler<GetPermissionsGroupedQuery, List<PermissionModuleResponse>>
{
    public async Task<Result<List<PermissionModuleResponse>>> Handle(
        GetPermissionsGroupedQuery request,
        CancellationToken cancellationToken)
    {
        await using DbConnection connection = await dbConnectionFactory.OpenConnectionAsync(cancellationToken);
        const string sql =
            """
            SELECT
                p.Id,
                p.Name,
                p.DisplayNameFa,
                p.Resource,
                p.ResourceFa,
                p.Application
            FROM [identity].Permissions AS p
            ORDER BY p.Application, p.Resource, p.DisplayNameFa, p.Id
            """;

        List<PermissionQueryItem> permissions =
            (await connection.QueryAsync<PermissionQueryItem>(
                new CommandDefinition(sql, cancellationToken: cancellationToken))).AsList();

        (_, _, string term) = PagingNormalizer.Normalize(1, 1, request.SearchTerm);
        if (term.Length > 0)
        {
            permissions = permissions
                .Where(item =>
                    item.Name.Contains(term, StringComparison.OrdinalIgnoreCase)
                    || item.DisplayNameFa.Contains(term, StringComparison.OrdinalIgnoreCase)
                    || item.Resource.Contains(term, StringComparison.OrdinalIgnoreCase)
                    || item.ResourceFa.Contains(term, StringComparison.OrdinalIgnoreCase)
                    || item.Id.ToString(CultureInfo.InvariantCulture).Contains(term, StringComparison.OrdinalIgnoreCase))
                .ToList();
        }

        List<PermissionModuleResponse> result =
        [
            .. permissions
                .GroupBy(item => (item.Application, item.Resource))
                .Select(group => new PermissionModuleResponse(
                    group.Key.Resource,
                    group.Select(item => item.ResourceFa)
                        .FirstOrDefault(name => !string.IsNullOrWhiteSpace(name)) ?? string.Empty,
                    group.Key.Application,
                    [.. group.Select(item => new PermissionItemResponse(
                        item.Id,
                        item.Name,
                        item.DisplayNameFa))]))
        ];

        return result;
    }

    private sealed record PermissionQueryItem(
        int Id,
        string Name,
        string DisplayNameFa,
        string Resource,
        string ResourceFa,
        int Application);
}
