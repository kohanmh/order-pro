using OrderPro.BuildingBlocks.Application.Data;
using OrderPro.BuildingBlocks.Infrastructure.Data.Queries;
using OrderPro.Modules.Engagement.Application.Export.Queries;

namespace OrderPro.Modules.Engagement.Infrastructure.Export.Queries;

internal sealed class EngagementExportQueryRepository(IDapperQueryExecutor<EngagementQueryModule> executor) : IEngagementExportQueryRepository
{
    public Task<IReadOnlyList<DiscountExportRow>> GetDiscountsAsync(bool activeOnly, CancellationToken cancellationToken)
    {
        const string sql =
            """
            SELECT d.Code, d.Name, d.Category, d.ValueKind, d.Value, d.IsActive, d.StartsAtUtc, d.EndsAtUtc
            FROM [engagement].Discounts AS d
            WHERE (@ActiveOnly = 0 OR d.IsActive = 1)
            ORDER BY d.Code;
            """;

        return executor.QueryAsync<DiscountExportRow>(QueryConsistency.Strong, "engagement.Export.Discounts", sql, new { ActiveOnly = activeOnly ? 1 : 0 }, cancellationToken);
    }

    public Task<IReadOnlyList<BannerExportRow>> GetBannersAsync(bool activeOnly, CancellationToken cancellationToken)
    {
        const string sql =
            """
            SELECT b.Title, b.MediaObjectKey, b.TargetPath, b.SortOrder, b.IsActive, b.StartsAtUtc, b.EndsAtUtc,
                   (SELECT STRING_AGG(CONVERT(nvarchar(36), bc.CustomerId), ',')
                    FROM [engagement].BannerCustomers AS bc
                    WHERE bc.BannerId = b.Id) AS CustomerIds,
                   (SELECT STRING_AGG(CONVERT(nvarchar(36), bcc.CustomerCategoryId), ',')
                    FROM [engagement].BannerCustomerCategories AS bcc
                    WHERE bcc.BannerId = b.Id) AS CustomerCategoryIds
            FROM [engagement].Banners AS b
            WHERE (@ActiveOnly = 0 OR b.IsActive = 1)
            ORDER BY b.SortOrder, b.CreatedAtUtc DESC;
            """;

        return executor.QueryAsync<BannerExportRow>(QueryConsistency.Strong, "engagement.Export.Banners", sql, new { ActiveOnly = activeOnly ? 1 : 0 }, cancellationToken);
    }
}