using System.Data.Common;
using Dapper;
using OrderPro.BuildingBlocks.Application.Data;
using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.FieldSales.Application.Abstractions.Customers;
using OrderPro.Modules.FieldSales.Application.RouteStores.Queries.Shared;
using OrderPro.Modules.FieldSales.Domain.SalesRoutes;

namespace OrderPro.Modules.FieldSales.Application.RouteStores.Queries.GetRouteStore;

internal sealed class GetRouteStoreQueryHandler(
    IDbConnectionFactory dbConnectionFactory,
    ICustomerStoreDirectory directory)
    : IQueryHandler<GetRouteStoreQuery, RouteStoreDetailResponse>
{
    public async Task<Result<RouteStoreDetailResponse>> Handle(
        GetRouteStoreQuery request,
        CancellationToken cancellationToken)
    {
        await using DbConnection connection = await dbConnectionFactory.OpenConnectionAsync();
        const string sql =
            """
            SELECT
                s.Id,
                s.Sequence,
                s.IsActive,
                s.StoreIsActive,
                s.Latitude,
                s.Longitude,
                s.NfcTagUid,
                s.QrCode,
                s.RouteId,
                r.Name AS RouteName,
                s.StoreId,
                s.CustomerId
            FROM [fieldsales].RouteStores AS s
            LEFT JOIN [fieldsales].SalesRoutes AS r ON r.Id = s.RouteId
            WHERE s.Id = @Id;
            """;

        RouteStoreDetailRow? row = await connection.QuerySingleOrDefaultAsync<RouteStoreDetailRow>(
            sql,
            new { request.Id });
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

    private sealed record RouteStoreDetailRow(
        Guid Id,
        int Sequence,
        bool IsActive,
        bool StoreIsActive,
        decimal? Latitude,
        decimal? Longitude,
        string? NfcTagUid,
        string? QrCode,
        Guid RouteId,
        string? RouteName,
        Guid StoreId,
        Guid CustomerId);
}
