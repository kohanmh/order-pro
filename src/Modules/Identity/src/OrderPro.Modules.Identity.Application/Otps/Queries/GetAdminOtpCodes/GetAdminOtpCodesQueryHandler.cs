using OrderPro.BuildingBlocks.Application.Data;
using OrderPro.BuildingBlocks.Application.Pagination;

namespace OrderPro.Modules.Identity.Application.Otps.Queries.GetAdminOtpCodes;

internal sealed class GetAdminOtpCodesQueryHandler(IDbConnectionFactory dbConnectionFactory)
    : IQueryHandler<GetAdminOtpCodesQuery, PaginatedResult<OtpCodeAdminItemResponse>>
{
    public async Task<Result<PaginatedResult<OtpCodeAdminItemResponse>>> Handle(
        GetAdminOtpCodesQuery request,
        CancellationToken cancellationToken)
    {
        (int page, int pageSize, string term) = PagingNormalizer.Normalize(request.Page, request.PageSize, request.SearchTerm);
        await using DbConnection connection = await dbConnectionFactory.OpenConnectionAsync(cancellationToken);
        const string baseSql =
            """
            FROM [identity].OtpCodes AS o
            WHERE
                @Search IS NULL
                OR @Search = ''
                OR LOWER(o.Mobile) LIKE '%' + LOWER(@Search) + '%'
                OR CONVERT(nvarchar(36), o.Id) LIKE '%' + @Search + '%'
                OR CONVERT(nvarchar(30), o.CreatedAtUtc, 126) LIKE '%' + @Search + '%'
                OR CONVERT(nvarchar(30), o.ExpiresAtUtc, 126) LIKE '%' + @Search + '%'
                OR CASE WHEN o.IsUsed = 1 THEN N'true' ELSE N'false' END LIKE '%' + LOWER(@Search) + '%'
                OR CASE WHEN o.IsUsed = 1 THEN N'1' ELSE N'0' END LIKE '%' + @Search + '%'
            """;

        int totalCount = await connection.ExecuteScalarAsync<int>(new CommandDefinition($"SELECT COUNT(*) {baseSql};", new { Search = term }, cancellationToken: cancellationToken));
        string dataSql =
            $"""
            SELECT o.Id, o.Mobile, o.IsUsed, o.CreatedAtUtc, o.ExpiresAtUtc
            {baseSql}
            ORDER BY o.CreatedAtUtc DESC
            OFFSET @Offset ROWS FETCH NEXT @PageSize ROWS ONLY;
            """;

        List<OtpCodeAdminItemResponse> items = (await connection.QueryAsync<OtpCodeAdminItemResponse>(new CommandDefinition(
            dataSql,
            new { Search = term, Offset = (page - 1) * pageSize, PageSize = pageSize }, cancellationToken: cancellationToken))).AsList();
        return new PaginatedResult<OtpCodeAdminItemResponse>(items, page, pageSize, totalCount);
    }
}
