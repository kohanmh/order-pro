using System.Data.Common;
using Dapper;
using OrderPro.BuildingBlocks.Application.Data;
using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.BuildingBlocks.Application.Pagination;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.MarketingIntel.Application.Abstractions.Identity;

namespace OrderPro.Modules.MarketingIntel.Application.Blacklist.Queries;

internal sealed class ListBlacklistQueryHandler(
    IDbConnectionFactory dbConnectionFactory,
    IUserDirectoryClient users) : IQueryHandler<ListBlacklistQuery, PaginatedResult<ListedBlacklist>>
{
    public async Task<Result<PaginatedResult<ListedBlacklist>>> Handle(
        ListBlacklistQuery request,
        CancellationToken cancellationToken)
    {
        (int page, int pageSize, _) = PagingNormalizer.Normalize(request.Page, request.PageSize, string.Empty);

        await using DbConnection connection = await dbConnectionFactory.OpenConnectionAsync(cancellationToken);
        const string fromSql = "FROM [marketingintel].[BlacklistEntries] AS b";

        int totalCount = await connection.ExecuteScalarAsync<int>(
            new CommandDefinition($"SELECT COUNT(*) {fromSql};", cancellationToken: cancellationToken));

        const string dataSql =
            $"""
            SELECT
                b.Id,
                b.UserId,
                b.Destination,
                b.Reason,
                b.IsActive
            {fromSql}
            ORDER BY b.CreatedAtUtc DESC, b.Id DESC
            OFFSET @Offset ROWS FETCH NEXT @PageSize ROWS ONLY;
            """;

        List<BlacklistRow> rows = (await connection.QueryAsync<BlacklistRow>(
            new CommandDefinition(
                dataSql,
                new { Offset = (page - 1) * pageSize, PageSize = pageSize },
                cancellationToken: cancellationToken))).AsList();

        IReadOnlyDictionary<Guid, string> userNames = await users.GetUserNamesAsync(
            [.. rows.Where(row => row.UserId is Guid id && id != Guid.Empty).Select(row => row.UserId!.Value).Distinct()],
            cancellationToken);

        List<ListedBlacklist> items =
        [
            .. rows.Select(row => new ListedBlacklist(
                row.Id,
                NamedOrNull(row.UserId, userNames),
                row.Destination,
                row.Reason,
                row.IsActive))
        ];

        return new PaginatedResult<ListedBlacklist>(items, page, pageSize, totalCount);
    }

    private static BlacklistNamedRef Named(Guid id, IReadOnlyDictionary<Guid, string> names) =>
        new(id, names.TryGetValue(id, out string? name) ? name : string.Empty);

    private static BlacklistNamedRef? NamedOrNull(Guid? id, IReadOnlyDictionary<Guid, string> names) =>
        id is Guid value && value != Guid.Empty ? Named(value, names) : null;

    private sealed record BlacklistRow(
        Guid Id,
        Guid? UserId,
        string Destination,
        string Reason,
        bool IsActive);
}
