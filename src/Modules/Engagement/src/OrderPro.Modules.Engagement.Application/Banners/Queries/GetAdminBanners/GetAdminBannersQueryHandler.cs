using System.Data.Common;
using Dapper;
using OrderPro.BuildingBlocks.Application.Data;
using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.BuildingBlocks.Application.Pagination;
using OrderPro.BuildingBlocks.Application.Storage;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.Engagement.Application.Abstractions.Idempotency;

namespace OrderPro.Modules.Engagement.Application.Banners.Queries.GetAdminBanners;

internal sealed class GetAdminBannersQueryHandler(
    IDbConnectionFactory dbConnectionFactory,
    IStorageProvider storage)
    : IQueryHandler<GetAdminBannersQuery, PaginatedResult<BannerAdminResponse>>
{
    public async Task<Result<PaginatedResult<BannerAdminResponse>>> Handle(
        GetAdminBannersQuery request,
        CancellationToken cancellationToken)
    {
        (int page, int pageSize, string term) = PagingNormalizer.Normalize(
            request.Page,
            request.PageSize,
            request.SearchTerm);

        const string baseSql =
            """
            FROM [engagement].Banners AS b
            WHERE @Search IS NULL OR @Search = '' OR b.Title LIKE '%' + @Search + '%'
            """;

        await using DbConnection connection = await dbConnectionFactory.OpenConnectionAsync();
        int totalCount = await connection.ExecuteScalarAsync<int>(
            $"SELECT COUNT(*) {baseSql};",
            new { Search = term });

        string dataSql =
            $"""
            SELECT 
                b.[Id], 
                b.[Title], 
                b.[MediaObjectKey], 
                b.[TargetPath], 
                b.[SortOrder], 
                b.[IsActive],
                b.[StartsAtUtc], 
                b.[EndsAtUtc], 
                b.[CreatedAtUtc], 
                b.[UpdatedAtUtc], 
                b.[AudienceJson],
                b.[RowVersion]
            {baseSql}
            ORDER BY b.SortOrder ASC, b.CreatedAtUtc DESC
            OFFSET @Offset ROWS
            FETCH NEXT @PageSize ROWS ONLY;
            """;

        List<BannerAdminRow> rows = (await connection.QueryAsync<BannerAdminRow>(
            dataSql,
            new { Search = term, Offset = (page - 1) * pageSize, PageSize = pageSize })).AsList();
        var items = rows.Select(row => BannerAdminMapping.ToResponse(row, storage)).ToList();
        return new PaginatedResult<BannerAdminResponse>(items, page, pageSize, totalCount);
    }
}

internal sealed record BannerAdminRow(
    Guid Id,
    string Title,
    string MediaObjectKey,
    string TargetPath,
    int SortOrder,
    bool IsActive,
    DateTime? StartsAtUtc,
    DateTime? EndsAtUtc,
    DateTime CreatedAtUtc,
    DateTime UpdatedAtUtc,
    string AudienceJson,
    byte[] RowVersion);

internal static class BannerAdminMapping
{
    public static BannerAdminResponse ToResponse(BannerAdminRow row, IStorageProvider storage) =>
        new(
            row.Id,
            row.Title,
            storage.ToPublicPath(row.MediaObjectKey),
            row.TargetPath,
            row.SortOrder,
            row.IsActive,
            row.StartsAtUtc,
            row.EndsAtUtc,
            row.CreatedAtUtc,
            row.UpdatedAtUtc,
            row.AudienceJson ?? "{}",
            Convert.ToBase64String(row.RowVersion ?? []));
}
