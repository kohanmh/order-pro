using System.Data.Common;
using Dapper;
using OrderPro.BuildingBlocks.Application.Data;
using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.MarketingIntel.Application.Abstractions.HostReads;
using OrderPro.Modules.MarketingIntel.Application.Abstractions.Identity;
using OrderPro.Modules.MarketingIntel.Application.HostReads.Queries.ListHosts.Responses;

namespace OrderPro.Modules.MarketingIntel.Application.JourneyRuns.Queries.ListJourneyRuns;

internal sealed class ListJourneyRunsQueryHandler(
    IDbConnectionFactory dbConnectionFactory,
    IUserDirectoryClient users,
    IHostDirectory host) : IQueryHandler<ListJourneyRunsQuery, IReadOnlyList<ListedJourneyRun>>
{
    public async Task<Result<IReadOnlyList<ListedJourneyRun>>> Handle(
        ListJourneyRunsQuery request,
        CancellationToken cancellationToken)
    {
        await using DbConnection connection = await dbConnectionFactory.OpenConnectionAsync(cancellationToken);
        const string sql =
            """
            SELECT
                r.Id,
                r.JourneyId,
                j.Name AS JourneyName,
                r.UserId,
                r.CustomerId,
                r.Status,
                r.Step,
                r.WaitUntilUtc
            FROM [marketingintel].[JourneyRuns] AS r
            LEFT JOIN [marketingintel].[Journeys] AS j ON j.Id = r.JourneyId
            ORDER BY r.UpdatedAtUtc DESC, r.Id DESC;
            """;

        List<JourneyRunRow> rows = (await connection.QueryAsync<JourneyRunRow>(
            new CommandDefinition(sql, cancellationToken: cancellationToken))).AsList();

        IReadOnlyDictionary<Guid, string> userNames = await users.GetUserNamesAsync(
            [.. rows.Select(row => row.UserId).Where(id => id != Guid.Empty).Distinct()],
            cancellationToken);
        IReadOnlyDictionary<Guid, string> customerNames = await LoadCustomerNamesAsync(
            host,
            [.. rows.Where(row => row.CustomerId is Guid).Select(row => row.CustomerId!.Value).Distinct()],
            cancellationToken);

        return rows.Select(row => new ListedJourneyRun(
            row.Id,
            Named(row.UserId, userNames),
            new JourneyRunNamedRef(row.JourneyId, row.JourneyName ?? string.Empty),
            NamedOrNull(row.CustomerId, customerNames),
            row.Status,
            row.Step,
            row.WaitUntilUtc)).ToArray();
    }

    internal static JourneyRunNamedRef Named(Guid id, IReadOnlyDictionary<Guid, string> names) =>
        new(id, names.TryGetValue(id, out string? name) ? name : string.Empty);

    internal static JourneyRunNamedRef? NamedOrNull(Guid? id, IReadOnlyDictionary<Guid, string> names) =>
        id is Guid value && value != Guid.Empty ? Named(value, names) : null;

    internal static async Task<IReadOnlyDictionary<Guid, string>> LoadCustomerNamesAsync(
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

    private sealed record JourneyRunRow(
        Guid Id,
        Guid JourneyId,
        string? JourneyName,
        Guid UserId,
        Guid? CustomerId,
        string Status,
        string Step,
        DateTime? WaitUntilUtc);
}
