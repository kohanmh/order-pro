using OrderPro.Modules.Engagement.Domain.Banners;
using System.Data.Common;
using Dapper;
using OrderPro.BuildingBlocks.Application.Data;
using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.BuildingBlocks.Application.Storage;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.Engagement.Application.Abstractions.Customers;
using OrderPro.Modules.Engagement.Application.Banners.Queries.GetAdminBanners;

namespace OrderPro.Modules.Engagement.Application.Banners.Queries.GetAdminBanner;

internal sealed class GetAdminBannerQueryHandler(
    IDbConnectionFactory dbConnectionFactory,
    IStorageProvider storage,
    ICustomersClient customersClient)
    : IQueryHandler<GetAdminBannerQuery, BannerAdminResponse>
{
    public async Task<Result<BannerAdminResponse>> Handle(
        GetAdminBannerQuery request,
        CancellationToken cancellationToken)
    {
        await using DbConnection connection = await dbConnectionFactory.OpenConnectionAsync(cancellationToken);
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
        using SqlMapper.GridReader grid = await connection.QueryMultipleAsync(new CommandDefinition(sql, new { request.Id }, cancellationToken: cancellationToken));
        BannerAdminRow? row = await grid.ReadSingleOrDefaultAsync<BannerAdminRow>();
        if (row is null)
        {
            return Result.Failure<BannerAdminResponse>(BannerErrors.NotFound(request.Id));
        }

        Guid[] customerIds = (await grid.ReadAsync<Guid>()).ToArray();
        Guid[] customerCategoryIds = (await grid.ReadAsync<Guid>()).ToArray();
        Task<IReadOnlyDictionary<Guid, string>> customerNamesTask =
            customersClient.GetCustomerNamesAsync(
                customerIds,
                request.AccessToken,
                cancellationToken);
        Task<IReadOnlyDictionary<Guid, string>> customerCategoryNamesTask =
            customersClient.GetCustomerCategoryNamesAsync(
                customerCategoryIds,
                request.AccessToken,
                cancellationToken);

        await Task.WhenAll(customerNamesTask, customerCategoryNamesTask);

        return BannerAdminMapping.ToResponse(
            row,
            storage,
            customerIds,
            customerCategoryIds,
            await customerNamesTask,
            await customerCategoryNamesTask);
    }
}
