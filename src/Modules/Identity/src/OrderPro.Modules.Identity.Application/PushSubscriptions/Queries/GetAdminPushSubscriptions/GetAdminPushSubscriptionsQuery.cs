using OrderPro.BuildingBlocks.Application.Data;
using OrderPro.BuildingBlocks.Application.Pagination;

namespace OrderPro.Modules.Identity.Application.PushSubscriptions.Queries.GetAdminPushSubscriptions;

public sealed record GetAdminPushSubscriptionsQuery(int Page, int PageSize, string SearchTerm = "")
    : IQuery<PaginatedResult<PushSubscriptionAdminItemResponse>>;

public sealed record PushSubscriptionAdminItemResponse(
    Guid Id,
    Guid UserId,
    string? UserMobile,
    string? UserName,
    string EndpointHost,
    bool IsActive,
    DateTime CreatedAtUtc,
    DateTime UpdatedAtUtc);

internal sealed class GetAdminPushSubscriptionsQueryHandler(IDbConnectionFactory dbConnectionFactory)
    : IQueryHandler<GetAdminPushSubscriptionsQuery, PaginatedResult<PushSubscriptionAdminItemResponse>>
{
    public async Task<Result<PaginatedResult<PushSubscriptionAdminItemResponse>>> Handle(
        GetAdminPushSubscriptionsQuery request,
        CancellationToken cancellationToken)
    {
        (int page, int pageSize, string term) = PagingNormalizer.Normalize(request.Page, request.PageSize, request.SearchTerm);
        await using DbConnection connection = await dbConnectionFactory.OpenConnectionAsync(cancellationToken);
        const string baseSql =
            """
            FROM [identity].PushSubscriptions AS p
            LEFT JOIN [identity].Users AS u ON u.Id = p.UserId
            WHERE
                @Search IS NULL
                OR @Search = ''
                OR LOWER(ISNULL(u.Mobile, '')) LIKE '%' + LOWER(@Search) + '%'
                OR LOWER(ISNULL(u.Email, '')) LIKE '%' + LOWER(@Search) + '%'
                OR LOWER(ISNULL(u.FirstName, '')) LIKE '%' + LOWER(@Search) + '%'
                OR LOWER(ISNULL(u.LastName, '')) LIKE '%' + LOWER(@Search) + '%'
                OR LOWER(LTRIM(RTRIM(ISNULL(u.FirstName, '') + N' ' + ISNULL(u.LastName, ''))))
                    LIKE '%' + LOWER(@Search) + '%'
                OR LOWER(ISNULL(u.Username, '')) LIKE '%' + LOWER(@Search) + '%'
                OR LOWER(ISNULL(p.Endpoint, '')) LIKE '%' + LOWER(@Search) + '%'
                OR CONVERT(nvarchar(36), p.Id) LIKE '%' + @Search + '%'
                OR CONVERT(nvarchar(36), p.UserId) LIKE '%' + @Search + '%'
            """;

        int totalCount = await connection.ExecuteScalarAsync<int>(new CommandDefinition($"SELECT COUNT(*) {baseSql};", new { Search = term }, cancellationToken: cancellationToken));
        string dataSql =
            $"""
            SELECT
                p.Id,
                p.UserId,
                u.Mobile AS UserMobile,
                LTRIM(RTRIM(ISNULL(u.FirstName, '') + N' ' + ISNULL(u.LastName, ''))) AS UserName,
                p.Endpoint AS EndpointHost,
                p.IsActive,
                p.CreatedAtUtc,
                p.UpdatedAtUtc
            {baseSql}
            ORDER BY p.UpdatedAtUtc DESC
            OFFSET @Offset ROWS FETCH NEXT @PageSize ROWS ONLY;
            """;

        List<PushSubscriptionAdminRow> rows = (await connection.QueryAsync<PushSubscriptionAdminRow>(new CommandDefinition(
            dataSql,
            new { Search = term, Offset = (page - 1) * pageSize, PageSize = pageSize }, cancellationToken: cancellationToken))).AsList();

        var items = rows.Select(row => new PushSubscriptionAdminItemResponse(
            row.Id,
            row.UserId,
            row.UserMobile,
            row.UserName,
            HostOf(row.EndpointHost),
            row.IsActive,
            row.CreatedAtUtc,
            row.UpdatedAtUtc)).ToList();

        return new PaginatedResult<PushSubscriptionAdminItemResponse>(items, page, pageSize, totalCount);
    }

    private static string HostOf(string? endpoint)
    {
        if (Uri.TryCreate(endpoint, UriKind.Absolute, out Uri? uri) && !string.IsNullOrWhiteSpace(uri.Host))
        {
            return uri.Host;
        }

        return "—";
    }

    private sealed record PushSubscriptionAdminRow(
        Guid Id,
        Guid UserId,
        string? UserMobile,
        string? UserName,
        string EndpointHost,
        bool IsActive,
        DateTime CreatedAtUtc,
        DateTime UpdatedAtUtc);
}
