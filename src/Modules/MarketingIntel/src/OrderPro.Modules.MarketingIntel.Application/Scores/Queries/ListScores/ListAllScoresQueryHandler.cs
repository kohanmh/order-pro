using System.Data.Common;
using Dapper;
using OrderPro.BuildingBlocks.Application.Data;
using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.MarketingIntel.Application.Abstractions.HostReads;
using OrderPro.Modules.MarketingIntel.Application.HostReads;

namespace OrderPro.Modules.MarketingIntel.Application.Scores.Queries.ListScores;

internal sealed class ListAllScoresQueryHandler(
    IDbConnectionFactory dbConnectionFactory,
    IHostDirectory host) : IQueryHandler<ListAllScoresQuery, IReadOnlyList<ListedScoreRow>>
{
    public async Task<Result<IReadOnlyList<ListedScoreRow>>> Handle(
        ListAllScoresQuery request,
        CancellationToken cancellationToken)
    {
        await using DbConnection connection = await dbConnectionFactory.OpenConnectionAsync();
        const string sql =
            """
            SELECT TOP (200)
                s.Id,
                s.UserId,
                s.CustomerId,
                s.ScoreName,
                s.Value,
                s.ComputedAtUtc
            FROM [marketingintel].[CustomerScores] AS s
            ORDER BY s.ComputedAtUtc DESC, s.Id DESC;
            """;

        List<ScoreRow> rows = (await connection.QueryAsync<ScoreRow>(
            new CommandDefinition(sql, cancellationToken: cancellationToken))).AsList();

        IReadOnlyDictionary<Guid, string> customerNames = await LoadCustomerNamesAsync(
            host,
            [.. rows.Where(row => row.CustomerId is Guid id && id != Guid.Empty).Select(row => row.CustomerId!.Value).Distinct()],
            cancellationToken);

        return rows.Select(row => new ListedScoreRow(
            row.Id,
            row.UserId,
            NamedOrNull(row.CustomerId, customerNames),
            row.ScoreName,
            row.Value,
            row.ComputedAtUtc)).ToArray();
    }

    private static ScoreNamedRef Named(Guid id, IReadOnlyDictionary<Guid, string> names) =>
        new(id, names.TryGetValue(id, out string? name) ? name : string.Empty);

    private static ScoreNamedRef? NamedOrNull(Guid? id, IReadOnlyDictionary<Guid, string> names) =>
        id is Guid value && value != Guid.Empty ? Named(value, names) : null;

    private static async Task<IReadOnlyDictionary<Guid, string>> LoadCustomerNamesAsync(
        IHostDirectory host,
        IReadOnlyList<Guid> customerIds,
        CancellationToken cancellationToken)
    {
        Dictionary<Guid, string> names = [];
        foreach (Guid customerId in customerIds)
        {
            HostCustomerResponse? customer = await host.GetCustomerAsync(customerId, cancellationToken);
            names[customerId] = customer?.Name ?? string.Empty;
        }

        return names;
    }

    private sealed record ScoreRow(
        Guid Id,
        Guid UserId,
        Guid? CustomerId,
        string ScoreName,
        decimal Value,
        DateTime ComputedAtUtc);
}
