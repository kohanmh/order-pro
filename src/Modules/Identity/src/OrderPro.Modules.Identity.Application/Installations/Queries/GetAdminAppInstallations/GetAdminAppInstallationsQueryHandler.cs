using System.Data.Common;
using Dapper;
using OrderPro.BuildingBlocks.Application.Data;
using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.BuildingBlocks.Application.Pagination;
using OrderPro.BuildingBlocks.Domain;

namespace OrderPro.Modules.Identity.Application.Installations.Queries.GetAdminAppInstallations;

internal sealed class GetAdminAppInstallationsQueryHandler(IDbConnectionFactory dbConnectionFactory)
    : IQueryHandler<GetAdminAppInstallationsQuery, PaginatedResult<AppInstallationAdminItemResponse>>
{
    public async Task<Result<PaginatedResult<AppInstallationAdminItemResponse>>> Handle(
        GetAdminAppInstallationsQuery request,
        CancellationToken cancellationToken)
    {
        (int page, int pageSize, string term) = PagingNormalizer.Normalize(request.Page, request.PageSize, request.SearchTerm);
        await using DbConnection connection = await dbConnectionFactory.OpenConnectionAsync();
        const string baseSql =
            """
            FROM [identity].AppInstallations AS i
            LEFT JOIN [identity].Users AS u ON u.Id = i.UserId
            WHERE
                @Search IS NULL
                OR @Search = ''
                OR LOWER(i.DeviceId) LIKE '%' + LOWER(@Search) + '%'
                OR LOWER(i.Platform) LIKE '%' + LOWER(@Search) + '%'
                OR LOWER(ISNULL(u.Mobile, '')) LIKE '%' + LOWER(@Search) + '%'
            """;

        int totalCount = await connection.ExecuteScalarAsync<int>($"SELECT COUNT(*) {baseSql};", new { Search = term });
        string dataSql =
            $"""
            SELECT
                i.Id,
                i.UserId,
                u.Mobile AS UserMobile,
                LTRIM(RTRIM(ISNULL(u.FirstName, '') + N' ' + ISNULL(u.LastName, ''))) AS UserName,
                i.DeviceId,
                i.Platform,
                i.IsActive,
                i.InstalledAtUtc,
                i.LastSeenUtc
            {baseSql}
            ORDER BY i.LastSeenUtc DESC
            OFFSET @Offset ROWS FETCH NEXT @PageSize ROWS ONLY;
            """;

        List<AppInstallationAdminItemResponse> items = (await connection.QueryAsync<AppInstallationAdminItemResponse>(
            dataSql,
            new { Search = term, Offset = (page - 1) * pageSize, PageSize = pageSize })).AsList();
        return new PaginatedResult<AppInstallationAdminItemResponse>(items, page, pageSize, totalCount);
    }
}
