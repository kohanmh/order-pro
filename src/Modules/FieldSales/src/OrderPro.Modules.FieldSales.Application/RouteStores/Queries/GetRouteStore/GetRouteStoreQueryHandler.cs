using OrderPro.Modules.FieldSales.Application.RouteStores.Queries.Persistence;
using OrderPro.BuildingBlocks.Application.Data;
using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.FieldSales.Application.Abstractions.Customers;
using OrderPro.Modules.FieldSales.Application.RouteStores.Queries.Shared;
using OrderPro.Modules.FieldSales.Domain.SalesRoutes;

namespace OrderPro.Modules.FieldSales.Application.RouteStores.Queries.GetRouteStore;

internal sealed class GetRouteStoreQueryHandler(
    IRouteStoreQueryRepository queries,
    ICustomerStoreDirectory directory)
    : IQueryHandler<GetRouteStoreQuery, RouteStoreDetailResponse>
{
    public async Task<Result<RouteStoreDetailResponse>> Handle(
        GetRouteStoreQuery request,
        CancellationToken cancellationToken)
    {
        RouteStoreDetailRow? row = await queries.GetRouteStoreAsync(request, cancellationToken);
        if (row is null)
        {
            return Result.Failure<RouteStoreDetailResponse>(SalesRouteErrors.RouteStoreNotFound(request.Id));
        }

        (IReadOnlyDictionary<Guid, string> stores, IReadOnlyDictionary<Guid, string> customers) =
            await RouteStoreNameComposer.LoadAsync(
                directory,
                [row.StoreId],
                [row.CustomerId],
                request.AccessToken,
                cancellationToken);

        return new RouteStoreDetailResponse(
            row.Id,
            row.Sequence,
            row.IsActive,
            row.StoreIsActive,
            row.Latitude,
            row.Longitude,
            row.NfcTagUid ?? string.Empty,
            row.QrCode ?? string.Empty,
            new RouteStoreNamedRef(row.RouteId, row.RouteName ?? string.Empty),
            RouteStoreNameComposer.Named(row.StoreId, stores),
            RouteStoreNameComposer.Named(row.CustomerId, customers));
    }
}
