using OrderPro.Modules.Engagement.Domain.Banners;
using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.BuildingBlocks.Application.Storage;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.Engagement.Application.Abstractions.Customers;
using OrderPro.Modules.Engagement.Application.Banners.Queries.GetAdminBanners;

namespace OrderPro.Modules.Engagement.Application.Banners.Queries.GetAdminBanner;

internal sealed class GetAdminBannerQueryHandler(
    IBannerQueryRepository queries,
    IStorageProvider storage,
    ICustomersClient customersClient)
    : IQueryHandler<GetAdminBannerQuery, BannerAdminResponse>
{
    public async Task<Result<BannerAdminResponse>> Handle(
        GetAdminBannerQuery request,
        CancellationToken cancellationToken)
    {
        (BannerAdminRow? row, IReadOnlyList<Guid> customerIds, IReadOnlyList<Guid> customerCategoryIds) =
            await queries.GetDetailAsync(request.Id, cancellationToken);
        if (row is null)
        {
            return Result.Failure<BannerAdminResponse>(BannerErrors.NotFound(request.Id));
        }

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
