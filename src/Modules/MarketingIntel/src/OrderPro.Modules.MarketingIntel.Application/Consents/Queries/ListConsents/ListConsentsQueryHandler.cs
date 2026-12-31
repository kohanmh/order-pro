using System.Data.Common;
using Dapper;
using OrderPro.BuildingBlocks.Application.Data;
using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.BuildingBlocks.Application.Pagination;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.Identity.PublicApi;
using OrderPro.Modules.MarketingIntel.Application.Abstractions.Identity;

namespace OrderPro.Modules.MarketingIntel.Application.Consents.Queries.ListConsents;

internal sealed class ListConsentsQueryHandler(
    IDbConnectionFactory dbConnectionFactory,
    IUserDirectoryClient users,
    IIdentityUserDirectoryApi identity) : IQueryHandler<ListConsentsQuery, PaginatedResult<ListedConsent>>
{
    public async Task<Result<PaginatedResult<ListedConsent>>> Handle(
        ListConsentsQuery request,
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
            FROM [marketingintel].[ConsentRecords] AS c
            WHERE (
                    @Search IS NULL
                    OR CONVERT(nvarchar(36), c.Id) LIKE N'%' + @Search + N'%'
                    OR CONVERT(nvarchar(36), c.UserId) LIKE N'%' + @Search + N'%'
                    OR LOWER(c.Destination) LIKE N'%' + LOWER(@Search) + N'%'
                    OR LOWER(c.Purpose) LIKE N'%' + LOWER(@Search) + N'%'
                    OR LOWER(c.Channel) LIKE N'%' + LOWER(@Search) + N'%'
                    OR LOWER(c.Decision) LIKE N'%' + LOWER(@Search) + N'%'
                    OR (@HasUserMatch = 1 AND c.UserId IN @UserIds)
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
                parameters,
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
