using System.Data.Common;
using Dapper;
using OrderPro.BuildingBlocks.Application.Clock;
using OrderPro.BuildingBlocks.Application.Data;
using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.BuildingBlocks.Application.Storage;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.Engagement.Application.Abstractions.Media;

namespace OrderPro.Modules.Engagement.Application.Banners.Queries.GetHomepageBanners;

internal sealed class GetHomepageBannersQueryHandler(
    IDbConnectionFactory dbConnectionFactory,
    IPushMediaStore mediaStore,
    IStorageProvider storage,
    IDateTimeProvider dateTimeProvider)
    : IQueryHandler<GetHomepageBannersQuery, IReadOnlyList<HomepageBannerResponse>>
{
    public async Task<Result<IReadOnlyList<HomepageBannerResponse>>> Handle(
        GetHomepageBannersQuery request,
        CancellationToken cancellationToken)
    {
        await using DbConnection connection = await dbConnectionFactory.OpenConnectionAsync();
        const string sql =
            """
            SELECT TOP (50)
                b.Id, b.Title, b.MediaObjectKey, b.TargetPath, b.SortOrder, b.AudienceJson
            FROM [engagement].Banners AS b
            WHERE b.IsActive = 1
              AND (b.StartsAtUtc IS NULL OR b.StartsAtUtc <= @Now)
              AND (b.EndsAtUtc IS NULL OR b.EndsAtUtc >= @Now)
            ORDER BY b.SortOrder ASC, b.CreatedAtUtc DESC;
            """;

        List<BannerRow> rows = (await connection.QueryAsync<BannerRow>(
            sql,
            new { Now = dateTimeProvider.UtcNow })).AsList();

        HomepageBannerResponse[] items = rows
            .Where(x =>
                BannerAudienceJson.Matches(x.AudienceJson, request.CustomerId, request.CustomerCategoryIds)
                && mediaStore.Exists(x.MediaObjectKey))
            .Take(5)
            .Select(x => new HomepageBannerResponse(
                x.Id,
                x.Title,
                string.IsNullOrEmpty(x.TargetPath)
                    ? $"/v1/engagement/public/banners/{x.Id:D}/media"
                    : storage.ToPublicPath(x.TargetPath),
                storage.ToPublicPath(x.TargetPath),
                x.SortOrder))
            .ToArray();

        return items;
    }

    private sealed record BannerRow(
        Guid Id,
        string Title,
        string MediaObjectKey,
        string TargetPath,
        int SortOrder,
        string? AudienceJson);
}
