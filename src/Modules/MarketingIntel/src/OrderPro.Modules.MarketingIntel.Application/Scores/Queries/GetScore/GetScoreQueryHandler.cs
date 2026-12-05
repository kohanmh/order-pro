using System.Data.Common;
using Dapper;
using OrderPro.BuildingBlocks.Application.Data;
using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.MarketingIntel.Application.Abstractions.HostReads;
using OrderPro.Modules.MarketingIntel.Application.Abstractions.Identity;
using OrderPro.Modules.MarketingIntel.Application.Scores.Queries.GetScores;
using OrderPro.Modules.MarketingIntel.Domain;

namespace OrderPro.Modules.MarketingIntel.Application.Scores.Queries.GetScore;

internal sealed class GetScoreQueryHandler(
    IDbConnectionFactory dbConnectionFactory,
    IUserDirectoryClient users,
    IHostDirectory host) : IQueryHandler<GetScoreQuery, ScoreResponse>
{
    public async Task<Result<ScoreResponse>> Handle(GetScoreQuery request, CancellationToken cancellationToken)
    {
        await using DbConnection connection = await dbConnectionFactory.OpenConnectionAsync(cancellationToken);
        const string sql =
            """
            SELECT
                s.Id,
                s.UserId,
                s.CustomerId,
                s.ScoreName,
                s.Value,
                s.Label,
                s.ComputedAtUtc
            FROM [marketingintel].[CustomerScores] AS s
            WHERE s.Id = @Id;
            """;

        ScoreRow? row = await connection.QuerySingleOrDefaultAsync<ScoreRow>(
            new CommandDefinition(sql, new { request.Id }, cancellationToken: cancellationToken));
        if (row is null)
        {
            return Result.Failure<ScoreResponse>(MarketingIntelErrors.NotFound);
        }

        IReadOnlyDictionary<Guid, string> userNames = await users.GetUserNamesAsync(
            row.UserId != Guid.Empty ? [row.UserId] : [],
            cancellationToken);
        IReadOnlyDictionary<Guid, string> customerNames = await GetScoresQueryHandler.LoadCustomerNamesAsync(
            host,
            row.CustomerId is Guid customerId && customerId != Guid.Empty ? [customerId] : [],
            cancellationToken);

        return new ScoreResponse(
            row.Id,
            GetScoresQueryHandler.Named(row.UserId, userNames),
            GetScoresQueryHandler.NamedOrNull(row.CustomerId, customerNames),
            row.ScoreName,
            row.Value,
            row.Label,
            row.ComputedAtUtc);
    }

    private sealed record ScoreRow(
        Guid Id,
        Guid UserId,
        Guid? CustomerId,
        string ScoreName,
        decimal Value,
        string Label,
        DateTime ComputedAtUtc);
}
