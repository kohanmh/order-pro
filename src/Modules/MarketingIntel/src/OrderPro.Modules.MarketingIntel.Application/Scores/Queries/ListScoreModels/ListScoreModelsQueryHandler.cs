using System.Data.Common;
using Dapper;
using OrderPro.BuildingBlocks.Application.Data;
using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.BuildingBlocks.Domain;

namespace OrderPro.Modules.MarketingIntel.Application.Scores.Queries.ListScoreModels;

internal sealed class ListScoreModelsQueryHandler(IDbConnectionFactory dbConnectionFactory)
    : IQueryHandler<ListScoreModelsQuery, IReadOnlyList<string>>
{
    public async Task<Result<IReadOnlyList<string>>> Handle(
        ListScoreModelsQuery request,
        CancellationToken cancellationToken)
    {
        await using DbConnection connection = await dbConnectionFactory.OpenConnectionAsync(cancellationToken);
        const string sql =
            """
            SELECT DISTINCT s.ScoreName
            FROM [marketingintel].[CustomerScores] AS s
            ORDER BY s.ScoreName;
            """;

        List<string> names = (await connection.QueryAsync<string>(
            new CommandDefinition(sql, cancellationToken: cancellationToken))).AsList();

        return names;
    }
}
