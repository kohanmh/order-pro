using System.Data.Common;
using Dapper;
using OrderPro.BuildingBlocks.Application.Data;
using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.BuildingBlocks.Domain;

namespace OrderPro.Modules.Identity.Application.Settings.Get;

internal sealed class ListAdminRuntimeSettingsQueryHandler(IDbConnectionFactory dbConnectionFactory)
    : IQueryHandler<ListAdminRuntimeSettingsQuery, IReadOnlyList<RuntimeSettingItemResponse>>
{
    public async Task<Result<IReadOnlyList<RuntimeSettingItemResponse>>> Handle(
        ListAdminRuntimeSettingsQuery request,
        CancellationToken cancellationToken)
    {
        await using DbConnection connection = await dbConnectionFactory.OpenConnectionAsync();
        const string sql =
            """
            SELECT
                s.[Key],
                s.[Title],
                s.[Value]
            FROM [identity].RuntimeSettings AS s
            ORDER BY s.[Key]
            """;

        List<RuntimeSettingItemResponse> items =
            (await connection.QueryAsync<RuntimeSettingItemResponse>(
                new CommandDefinition(sql, cancellationToken: cancellationToken))).AsList();

        return items;
    }
}
