using System.Data.Common;
using Dapper;
using OrderPro.BuildingBlocks.Application.Data;
using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.MarketingIntel.Application.Abstractions.Identity;

namespace OrderPro.Modules.MarketingIntel.Application.Consents.Queries.ListConsents;

internal sealed class ListConsentsQueryHandler(
    IDbConnectionFactory dbConnectionFactory,
    IUserDirectoryClient users) : IQueryHandler<ListConsentsQuery, IReadOnlyList<ListedConsent>>
{
    public async Task<Result<IReadOnlyList<ListedConsent>>> Handle(
        ListConsentsQuery request,
        CancellationToken cancellationToken)
    {
        int take = request.Take < 1 ? 50 : Math.Min(request.Take, 200);

        await using DbConnection connection = await dbConnectionFactory.OpenConnectionAsync();
        const string sql =
            """
            SELECT TOP (@Take)
                c.Id,
                c.UserId,
                c.Destination,
                c.Purpose,
                c.Channel,
                c.Decision,
                c.RecordedAtUtc,
                c.GrantedAtUtc,
                c.RevokedAtUtc
            FROM [marketingintel].[ConsentRecords] AS c
            ORDER BY c.RecordedAtUtc DESC, c.Id DESC;
            """;

        List<ConsentRow> rows = (await connection.QueryAsync<ConsentRow>(
            new CommandDefinition(sql, new { Take = take }, cancellationToken: cancellationToken))).AsList();

        IReadOnlyDictionary<Guid, string> userNames = await users.GetUserNamesAsync(
            [.. rows.Where(row => row.UserId is Guid id && id != Guid.Empty).Select(row => row.UserId!.Value).Distinct()],
            cancellationToken);

        return rows.Select(row => new ListedConsent(
            row.Id,
            NamedOrNull(row.UserId, userNames),
            row.Destination,
            row.Purpose,
            row.Channel,
            row.Decision,
            row.RecordedAtUtc,
            row.GrantedAtUtc,
            row.RevokedAtUtc)).ToArray();
    }

    internal static ConsentNamedRef Named(Guid id, IReadOnlyDictionary<Guid, string> names) =>
        new(id, names.TryGetValue(id, out string? name) ? name : string.Empty);

    internal static ConsentNamedRef? NamedOrNull(Guid? id, IReadOnlyDictionary<Guid, string> names) =>
        id is Guid value && value != Guid.Empty ? Named(value, names) : null;

    private sealed record ConsentRow(
        Guid Id,
        Guid? UserId,
        string Destination,
        string Purpose,
        string Channel,
        string Decision,
        DateTime RecordedAtUtc,
        DateTime? GrantedAtUtc,
        DateTime? RevokedAtUtc);
}
