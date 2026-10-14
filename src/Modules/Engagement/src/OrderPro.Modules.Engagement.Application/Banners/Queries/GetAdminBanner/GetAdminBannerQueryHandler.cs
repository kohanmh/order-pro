using System.Data.Common;
using Dapper;
using OrderPro.BuildingBlocks.Application.Data;
using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.BuildingBlocks.Application.Storage;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.Engagement.Application.Banners.Queries.GetAdminBanners;
using OrderPro.Modules.Engagement.Domain.Banners;

namespace OrderPro.Modules.Engagement.Application.Banners.Queries.GetAdminBanner;

internal sealed class GetAdminBannerQueryHandler(
    IDbConnectionFactory dbConnectionFactory,
    IStorageProvider storage)
    : IQueryHandler<GetAdminBannerQuery, BannerAdminResponse>
{
    public async Task<Result<BannerAdminResponse>> Handle(
        GetAdminBannerQuery request,
        CancellationToken cancellationToken)
    {
        await using DbConnection connection = await dbConnectionFactory.OpenConnectionAsync();
        const string sql =
            """
            SELECT b.Id, b.Title, b.MediaObjectKey, b.TargetPath, b.SortOrder, b.IsActive,
                   b.StartsAtUtc, b.EndsAtUtc, b.CreatedAtUtc, b.UpdatedAtUtc, b.AudienceJson, b.RowVersion
            FROM [engagement].Banners AS b
            WHERE b.Id = @Id;
            """;
        BannerAdminRow? row = await connection.QuerySingleOrDefaultAsync<BannerAdminRow>(sql, new { request.Id });
        return row is null
            ? Result.Failure<BannerAdminResponse>(BannerErrors.NotFound(request.Id))
            : BannerAdminMapping.ToResponse(row, storage);
    }
}
