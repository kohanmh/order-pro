using OrderPro.Modules.Identity.Application.Otps.Queries.GetAdminOtpCodes;
using OrderPro.BuildingBlocks.Application.Data;
using OrderPro.BuildingBlocks.Infrastructure.Data.Queries;
using OrderPro.Modules.Identity.Application.Otps.Queries;
using OrderPro.Modules.Identity.Application.Otps.Queries.GetAdminOtpCode;
using OrderPro.Modules.Identity.Domain.Otps;

namespace OrderPro.Modules.Identity.Infrastructure.Otps.Queries;

internal sealed class OtpAdminQueryRepository(IDapperQueryExecutor<IdentityQueryModule> executor) : IOtpAdminQueryRepository
{
    public Task<OtpCodeAdminResponse?> GetByIdAsync(Guid id, CancellationToken cancellationToken)
    {
        const string sql =
            """
            SELECT o.Id, o.Mobile, o.IsUsed, o.CreatedAtUtc, o.ExpiresAtUtc
            FROM [identity].OtpCodes AS o
            WHERE o.Id = @Id;
            """;
        return executor.QuerySingleOrDefaultAsync<OtpCodeAdminResponse>(QueryConsistency.Strong, "identity.OtpAdmin.GetByIdAsync", sql, new { Id = id }, cancellationToken);
    }

    public Task<(int TotalCount, IReadOnlyList<OtpCodeAdminItemResponse> Items)> GetPageAsync(string term, int page, int pageSize, CancellationToken cancellationToken)
    {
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
        string dataSql =
            $"""
            SELECT o.Id, o.Mobile, o.IsUsed, o.CreatedAtUtc, o.ExpiresAtUtc
            {baseSql}
            ORDER BY o.CreatedAtUtc DESC
            OFFSET @Offset ROWS FETCH NEXT @PageSize ROWS ONLY;
            """;
        string countSql = $"SELECT COUNT(*) {baseSql};";
        return executor.QueryPageAsync<OtpCodeAdminItemResponse>(QueryConsistency.Eventual, "identity.OtpAdmin.GetPageAsync", countSql + "\n" + dataSql, new { Search = term, Offset = (page - 1) * pageSize, PageSize = pageSize }, cancellationToken);
    }
}
