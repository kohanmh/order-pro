using OrderPro.BuildingBlocks.Application.Data;
using OrderPro.BuildingBlocks.Infrastructure.Data.Queries;
using OrderPro.Modules.Engagement.Application.Banners.Queries;
using OrderPro.Modules.Engagement.Application.Banners.Queries.GetAdminBanners;

namespace OrderPro.Modules.Engagement.Infrastructure.Banners.Queries;

internal sealed class BannerQueryRepository(IDapperQueryExecutor<EngagementQueryModule> executor) : IBannerQueryRepository
{
    public Task<(BannerAdminRow? Header, IReadOnlyList<Guid> CustomerIds, IReadOnlyList<Guid> CategoryIds)> GetDetailAsync(Guid id, CancellationToken cancellationToken)
    {
        const string sql =
            """
            SELECT b.Id, b.Title, b.MediaObjectKey, b.IsActive,
                   b.StartsAtUtc, b.EndsAtUtc, b.CreatedAtUtc, b.UpdatedAtUtc, b.RowVersion
            FROM [engagement].Banners AS b
            WHERE b.Id = @Id;

            SELECT bc.CustomerId
            FROM [engagement].BannerCustomers AS bc
            WHERE bc.BannerId = @Id;

            SELECT bcc.CustomerCategoryId
            FROM [engagement].BannerCustomerCategories AS bcc
            WHERE bcc.BannerId = @Id;
            """;

        return executor.QueryDetailAsync<BannerAdminRow, Guid, Guid>(QueryConsistency.Strong, "engagement.Banner.Detail", sql, new { Id = id }, cancellationToken);
    }

    public Task<(int TotalCount, IReadOnlyList<BannerAdminListRow> Items)> GetPageAsync(string term, int page, int pageSize, bool? isActive, DateTime? startsFromUtc, DateTime? startsToUtc, CancellationToken cancellationToken)
    {
        const string baseSql =
            """
            FROM [engagement].Banners AS b
            WHERE (@Search IS NULL OR @Search = '' OR b.Title LIKE '%' + @Search + '%')
              AND (@IsActive IS NULL OR b.IsActive = @IsActive)
              AND (@StartsFromUtc IS NULL OR b.StartsAtUtc >= @StartsFromUtc)
              AND (@StartsToUtc IS NULL OR b.StartsAtUtc < DATEADD(day, 1, @StartsToUtc))
            """;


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


        return executor.QueryPageAsync<BannerAdminListRow>(QueryConsistency.Eventual, "engagement.Banner.Page",
            $"SELECT COUNT(*) {baseSql};\n{dataSql}", new { Search = term, IsActive = isActive, StartsFromUtc = startsFromUtc, StartsToUtc = startsToUtc, Offset = (page - 1) * pageSize, PageSize = pageSize }, cancellationToken);
    }

    public Task<IReadOnlyList<HomepageBannerRow>> GetHomepageAsync(Guid customerId, Guid[] customerCategoryIds, string? search, DateTime now, CancellationToken cancellationToken)
    {
        const string sql =
            """
            SELECT TOP (5)
                b.Id, b.Title, b.MediaObjectKey, b.TargetPath, b.SortOrder
            FROM [engagement].Banners AS b
            WHERE b.IsActive = 1
              AND (b.StartsAtUtc IS NULL OR b.StartsAtUtc <= @Now)
              AND (b.EndsAtUtc IS NULL OR b.EndsAtUtc >= @Now)
              AND (
                    @HasAudienceContext = 0
                    OR
                    (
                        NOT EXISTS (
                            SELECT 1 FROM [engagement].BannerCustomers AS bc
                            WHERE bc.BannerId = b.Id)
                        AND NOT EXISTS (
                            SELECT 1 FROM [engagement].BannerCustomerCategories AS bcc
                            WHERE bcc.BannerId = b.Id)
                    )
                    OR (@CustomerId <> '00000000-0000-0000-0000-000000000000' AND EXISTS (
                        SELECT 1 FROM [engagement].BannerCustomers AS bc
                        WHERE bc.BannerId = b.Id AND bc.CustomerId = @CustomerId))
                    OR (@HasCustomerCategories = 1 AND EXISTS (
                        SELECT 1 FROM [engagement].BannerCustomerCategories AS bcc
                        WHERE bcc.BannerId = b.Id AND bcc.CustomerCategoryId IN @CustomerCategoryIds))
              )
              AND (
                    @Search IS NULL
                    OR CONVERT(nvarchar(36), b.Id) LIKE N'%' + @Search + N'%'
                    OR LOWER(b.Title) LIKE N'%' + LOWER(@Search) + N'%'
                    OR LOWER(b.TargetPath) LIKE N'%' + LOWER(@Search) + N'%'
                  )
            ORDER BY b.SortOrder ASC, b.CreatedAtUtc DESC;
            """;


        return executor.QueryAsync<HomepageBannerRow>(QueryConsistency.Strong, "engagement.Banner.Homepage", sql,
            new
            {
                Now = now,
                CustomerId = customerId,
                HasAudienceContext = customerId != Guid.Empty || customerCategoryIds.Length > 0 ? 1 : 0,
                HasCustomerCategories = customerCategoryIds.Length > 0 ? 1 : 0,
                CustomerCategoryIds = customerCategoryIds.Length > 0 ? customerCategoryIds : [Guid.Empty],
                Search = search
            }, cancellationToken);
    }

    public Task<string?> GetMediaAsync(Guid id, DateTime now, CancellationToken cancellationToken)
    {
        const string sql =
            """
            SELECT b.MediaObjectKey
            FROM [engagement].Banners AS b
            WHERE b.Id = @Id
              AND b.IsActive = 1
              AND (b.StartsAtUtc IS NULL OR b.StartsAtUtc <= @Now)
              AND (b.EndsAtUtc IS NULL OR b.EndsAtUtc >= @Now);
            """;


        return executor.QuerySingleOrDefaultAsync<string>(QueryConsistency.Strong, "engagement.Banner.Media", sql, new { Id = id, Now = now }, cancellationToken);
    }
}