using System.Data.Common;
using Dapper;
using OrderPro.BuildingBlocks.Application.Data;
using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.BuildingBlocks.Application.Pagination;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.MarketingIntel.Application.Abstractions.Identity;

namespace OrderPro.Modules.MarketingIntel.Application.Consents.Queries.ListConsents;

internal sealed class ListConsentsQueryHandler(
    IDbConnectionFactory dbConnectionFactory,
    IUserDirectoryClient users) : IQueryHandler<ListConsentsQuery, PaginatedResult<ListedConsent>>
{
    public async Task<Result<PaginatedResult<ListedConsent>>> Handle(
        ListConsentsQuery request,
        CancellationToken cancellationToken)
    {
        int page = request.Page < 1 ? 1 : request.Page;
        int pageSize = request.PageSize switch
        {
            < 1 => 10,
            > 100 => 100,
            _ => request.PageSize
        };

        await using DbConnection connection = await dbConnectionFactory.OpenConnectionAsync();
        const string fromSql = "FROM [marketingintel].[ConsentRecords] AS c";

        int totalCount = await connection.ExecuteScalarAsync<int>(
            new CommandDefinition($"SELECT COUNT(*) {fromSql};", cancellationToken: cancellationToken));

        const string dataSql =
            $"""
            SELECT
                c.Id,
                c.UserId,
                c.Destination,
                c.Purpose,
                c.Channel,
                c.Decision,
                c.RecordedAtUtc,
                c.GrantedAtUtc,
                c.RevokedAtUtc
            {fromSql}
            ORDER BY c.RecordedAtUtc DESC, c.Id DESC
            OFFSET @Offset ROWS FETCH NEXT @PageSize ROWS ONLY;
            """;

        List<ConsentRow> rows = (await connection.QueryAsync<ConsentRow>(
            new CommandDefinition(
                dataSql,
                new { Offset = (page - 1) * pageSize, PageSize = pageSize },
                cancellationToken: cancellationToken))).AsList();

        IReadOnlyDictionary<Guid, string> userNames = await users.GetUserNamesAsync(
            [.. rows.Where(row => row.UserId is Guid id && id != Guid.Empty).Select(row => row.UserId!.Value).Distinct()],
            cancellationToken);

        List<ListedConsent> items =
        [
            .. rows.Select(row => new ListedConsent(
                row.Id,
                NamedOrNull(row.UserId, userNames),
                row.Destination,
                row.Purpose,
                row.Channel,
                row.Decision,
                row.RecordedAtUtc,
                row.GrantedAtUtc,
                row.RevokedAtUtc))
        ];

        return new PaginatedResult<ListedConsent>(items, page, pageSize, totalCount);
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
