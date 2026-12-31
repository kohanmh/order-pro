using System.Data.Common;
using Dapper;
using OrderPro.BuildingBlocks.Application.Data;
using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.BuildingBlocks.Application.Pagination;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.Identity.PublicApi;
using OrderPro.Modules.MarketingIntel.Application.Abstractions.Identity;

namespace OrderPro.Modules.MarketingIntel.Application.Blacklist.Queries;

internal sealed class ListBlacklistQueryHandler(
    IDbConnectionFactory dbConnectionFactory,
    IUserDirectoryClient users,
    IIdentityUserDirectoryApi identity) : IQueryHandler<ListBlacklistQuery, PaginatedResult<ListedBlacklist>>
{
    public async Task<Result<PaginatedResult<ListedBlacklist>>> Handle(
        ListBlacklistQuery request,
        CancellationToken cancellationToken)
    {
        (int page, int pageSize, string term) = PagingNormalizer.Normalize(request.Page, request.PageSize, request.SearchTerm);
        string? search = term.Length == 0 ? null : term;

        Guid[] matchedUserIds = [];
        if (search is not null)
        {
            matchedUserIds =
            [
                .. (await identity.SearchUserIdsAsync(search, cancellationToken))
                    .Where(id => id != Guid.Empty)
                    .Distinct()
            ];
        }

        bool hasUserMatch = matchedUserIds.Length > 0;

        await using DbConnection connection = await dbConnectionFactory.OpenConnectionAsync(cancellationToken);
        const string fromSql =
            """
            FROM [marketingintel].[BlacklistEntries] AS b
            WHERE (
                    @Search IS NULL
                    OR CONVERT(nvarchar(36), b.Id) LIKE N'%' + @Search + N'%'
                    OR CONVERT(nvarchar(36), b.UserId) LIKE N'%' + @Search + N'%'
                    OR LOWER(b.Destination) LIKE N'%' + LOWER(@Search) + N'%'
                    OR LOWER(b.Reason) LIKE N'%' + LOWER(@Search) + N'%'
                    OR (@HasUserMatch = 1 AND b.UserId IN @UserIds)
                  )
            """;
        var parameters = new
        {
            Search = search,
            HasUserMatch = hasUserMatch ? 1 : 0,
            UserIds = hasUserMatch ? matchedUserIds : [Guid.Empty],
            Offset = (page - 1) * pageSize,
            PageSize = pageSize
        };

        int totalCount = await connection.ExecuteScalarAsync<int>(
            new CommandDefinition($"SELECT COUNT(*) {fromSql};", parameters, cancellationToken: cancellationToken));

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
                parameters,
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
