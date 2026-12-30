using System.Data.Common;
using Dapper;
using OrderPro.BuildingBlocks.Application.Data;
using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.BuildingBlocks.Application.Pagination;
using OrderPro.BuildingBlocks.Application.Storage;
using OrderPro.BuildingBlocks.Domain;

namespace OrderPro.Modules.Engagement.Application.Banners.Queries.GetAdminBanners;

internal sealed class GetAdminBannersQueryHandler(
    IDbConnectionFactory dbConnectionFactory,
    IStorageProvider storage)
    : IQueryHandler<GetAdminBannersQuery, PaginatedResult<BannerAdminListItemResponse>>
{
    public async Task<Result<PaginatedResult<BannerAdminListItemResponse>>> Handle(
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
            WHERE (@Search IS NULL OR @Search = '' OR b.Title LIKE '%' + @Search + '%')
              AND (@IsActive IS NULL OR b.IsActive = @IsActive)
              AND (@StartsFromUtc IS NULL OR b.StartsAtUtc >= @StartsFromUtc)
              AND (@StartsToUtc IS NULL OR b.StartsAtUtc < DATEADD(day, 1, @StartsToUtc))
            """;

        await using DbConnection connection = await dbConnectionFactory.OpenConnectionAsync(cancellationToken);
        int totalCount = await connection.ExecuteScalarAsync<int>(new CommandDefinition(
            $"SELECT COUNT(*) {baseSql};",
            new { Search = term, request.IsActive, request.StartsFromUtc, request.StartsToUtc }, cancellationToken: cancellationToken));

        string dataSql =
            $"""
            SELECT
                b.[Id],
                b.[Title],
                b.[MediaObjectKey],
                b.[IsActive],
                b.[StartsAtUtc],
                b.[EndsAtUtc],
                b.[RowVersion]
            {baseSql}
            ORDER BY b.SortOrder ASC, b.CreatedAtUtc DESC
            OFFSET @Offset ROWS
            FETCH NEXT @PageSize ROWS ONLY;
            """;

        List<BannerAdminListRow> rows = (await connection.QueryAsync<BannerAdminListRow>(new CommandDefinition(
            dataSql,
            new { Search = term, request.IsActive, request.StartsFromUtc, request.StartsToUtc, Offset = (page - 1) * pageSize, PageSize = pageSize }, cancellationToken: cancellationToken))).AsList();
        var items = rows.Select(row => BannerAdminMapping.ToListResponse(row, storage)).ToList();
        return new PaginatedResult<BannerAdminListItemResponse>(items, page, pageSize, totalCount);
    }
}

internal sealed record BannerAdminListRow(
    Guid Id,
    string Title,
    string MediaObjectKey,
    bool IsActive,
    DateTime? StartsAtUtc,
    DateTime? EndsAtUtc,
    byte[] RowVersion);

internal sealed record BannerAdminRow(
    Guid Id,
    string Title,
    string MediaObjectKey,
    bool IsActive,
    DateTime? StartsAtUtc,
    DateTime? EndsAtUtc,
    DateTime CreatedAtUtc,
    DateTime UpdatedAtUtc,
    byte[] RowVersion);

internal static class BannerAdminMapping
{
    public static BannerAdminListItemResponse ToListResponse(
        BannerAdminListRow row,
        IStorageProvider storage) =>
        new(
            row.Id,
            row.Title,
            storage.ToPublicPath(row.MediaObjectKey),
            row.IsActive,
            row.StartsAtUtc,
            row.EndsAtUtc,
            Convert.ToBase64String(row.RowVersion ?? []));

    public static BannerAdminResponse ToResponse(
        BannerAdminRow row,
        IStorageProvider storage,
        IReadOnlyList<Guid>? customerIds = null,
        IReadOnlyList<Guid>? customerCategoryIds = null,
        IReadOnlyDictionary<Guid, string>? customerNames = null,
        IReadOnlyDictionary<Guid, string>? customerCategoryNames = null) =>
        new(
            row.Id,
            row.Title,
            storage.ToPublicPath(row.MediaObjectKey),
            row.IsActive,
            row.StartsAtUtc,
            row.EndsAtUtc,
            row.CreatedAtUtc,
            row.UpdatedAtUtc,
            Convert.ToBase64String(row.RowVersion ?? []),
            [.. (customerIds ?? []).Select(id =>
                new BannerCustomerAdminResponse(
                    id,
                    customerNames?.GetValueOrDefault(id) ?? string.Empty))],
            [.. (customerCategoryIds ?? []).Select(id =>
                new BannerCustomerCategoryAdminResponse(
                    id,
                    customerCategoryNames?.GetValueOrDefault(id) ?? string.Empty))]);
}
