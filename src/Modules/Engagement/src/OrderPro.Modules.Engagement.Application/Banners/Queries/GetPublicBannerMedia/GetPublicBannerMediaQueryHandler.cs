using OrderPro.Modules.Engagement.Domain.Banners;
using System.Data.Common;
using Dapper;
using OrderPro.BuildingBlocks.Application.Clock;
using OrderPro.BuildingBlocks.Application.Data;
using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.BuildingBlocks.Domain;

namespace OrderPro.Modules.Engagement.Application.Banners.Queries.GetPublicBannerMedia;

internal sealed class GetPublicBannerMediaQueryHandler(
    IDbConnectionFactory dbConnectionFactory,
    IDateTimeProvider dateTimeProvider)
    : IQueryHandler<GetPublicBannerMediaQuery, PublicMediaKeyResponse>
{
    public async Task<Result<PublicMediaKeyResponse>> Handle(
        GetPublicBannerMediaQuery request,
        CancellationToken cancellationToken)
    {
        await using DbConnection connection = await dbConnectionFactory.OpenConnectionAsync(cancellationToken);
        const string sql =
            """
            SELECT b.MediaObjectKey
            FROM [engagement].Banners AS b
            WHERE b.Id = @Id
              AND b.IsActive = 1
              AND (b.StartsAtUtc IS NULL OR b.StartsAtUtc <= @Now)
              AND (b.EndsAtUtc IS NULL OR b.EndsAtUtc >= @Now);
            """;

        string? key = await connection.QuerySingleOrDefaultAsync<string>(new CommandDefinition(
            sql,
            new { request.Id, Now = dateTimeProvider.UtcNow }, cancellationToken: cancellationToken));
        return key is null
            ? Result.Failure<PublicMediaKeyResponse>(BannerErrors.NotFound(request.Id))
            : new PublicMediaKeyResponse(key);
    }
}
