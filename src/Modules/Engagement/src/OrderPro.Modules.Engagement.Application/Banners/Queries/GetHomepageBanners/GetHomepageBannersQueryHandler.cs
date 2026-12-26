using System.Data.Common;
using Dapper;
using OrderPro.BuildingBlocks.Application.Clock;
using OrderPro.BuildingBlocks.Application.Data;
using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.BuildingBlocks.Application.Pagination;
using OrderPro.BuildingBlocks.Application.Storage;
using OrderPro.BuildingBlocks.Domain;
namespace OrderPro.Modules.Engagement.Application.Banners.Queries.GetHomepageBanners;

internal sealed class GetHomepageBannersQueryHandler(
    IDbConnectionFactory dbConnectionFactory,
    IStorageProvider storage,
    IDateTimeProvider dateTimeProvider)
    : IQueryHandler<GetHomepageBannersQuery, IReadOnlyList<HomepageBannerResponse>>
{
    public async Task<Result<IReadOnlyList<HomepageBannerResponse>>> Handle(
        GetHomepageBannersQuery request,
        CancellationToken cancellationToken)
    {
        (_, _, string term) = PagingNormalizer.Normalize(1, 1, request.SearchTerm);
        string? search = term.Length == 0 ? null : term;

        await using DbConnection connection = await dbConnectionFactory.OpenConnectionAsync(cancellationToken);
        Guid customerId = request.CustomerId ?? Guid.Empty;
        Guid[] customerCategoryIds = request.CustomerCategoryIds?
            .Where(x => x != Guid.Empty)
            .Distinct()
            .ToArray() ?? [];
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

        List<BannerRow> rows = (await connection.QueryAsync<BannerRow>(new CommandDefinition(
            sql,
            new
            {
                Now = dateTimeProvider.UtcNow,
                CustomerId = customerId,
                HasAudienceContext = customerId != Guid.Empty || customerCategoryIds.Length > 0 ? 1 : 0,
                HasCustomerCategories = customerCategoryIds.Length > 0 ? 1 : 0,
                CustomerCategoryIds = customerCategoryIds.Length > 0 ? customerCategoryIds : [Guid.Empty],
                Search = search
            }, cancellationToken: cancellationToken))).AsList();

        HomepageBannerResponse[] items = rows
            .Select(x => new HomepageBannerResponse(
                x.Id,
                x.Title,
                string.IsNullOrEmpty(x.MediaObjectKey)
                    ? $"/v1/engagement/public/banners/{x.Id:D}/media"
                    : storage.ToPublicPath(x.MediaObjectKey),
                x.TargetPath,
                x.SortOrder))
            .ToArray();

        return items;
    }

    private sealed record BannerRow(
        Guid Id,
        string Title,
        string MediaObjectKey,
        string TargetPath,
        int SortOrder);
}
