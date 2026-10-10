using System.Data.Common;
using Dapper;
using OrderPro.BuildingBlocks.Application.Clock;
using OrderPro.BuildingBlocks.Application.Data;
using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.Ordering.Application.Abstractions.Pricing;

namespace OrderPro.Modules.Ordering.Application.Routing.Queries.GetDeliverySlots;

internal sealed class GetDeliverySlotsQueryHandler(
    IDbConnectionFactory dbConnectionFactory,
    IVendorBranchLookupClient vendorBranchLookup,
    IDateTimeZoneConverter zones)
    : IQueryHandler<GetDeliverySlotsQuery, IReadOnlyList<DeliverySlotResponse>>
{
    public async Task<Result<IReadOnlyList<DeliverySlotResponse>>> Handle(
        GetDeliverySlotsQuery request,
        CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        await using DbConnection connection = await dbConnectionFactory.OpenConnectionAsync();
        const string sql =
            """
            SELECT
                s.[Id],
                s.[VendorBranchId],
                s.[ServiceDate],
                s.[StartsAt],
                s.[EndsAt],
                s.[CapacityOrders],
                s.[ReservedOrders],
                s.[IsActive],
                s.[RowVersion]
            FROM [ordering].DeliverySlots AS s
            WHERE (@ServiceDate IS NULL OR s.ServiceDate = @ServiceDate)
              AND (@VendorBranchId IS NULL OR s.VendorBranchId = @VendorBranchId)
            ORDER BY s.ServiceDate, s.StartsAt
            """;

        List<DeliverySlotRow> rows = (await connection.QueryAsync<DeliverySlotRow>(
            sql,
            new
            {
                ServiceDate = request.ServiceDate?.ToDateTime(),
                request.VendorBranchId
            })).AsList();

        IReadOnlyDictionary<Guid, VendorBranchLookupItem> branches = await vendorBranchLookup.GetByIdsAsync(
            [.. rows.Select(row => row.VendorBranchId).Distinct()],
            request.AccessToken,
            cancellationToken);

        return rows.Select(row => RoutingMaps.Slot(
            row,
            branches.TryGetValue(row.VendorBranchId, out VendorBranchLookupItem? branch) ? branch.Name : string.Empty,
            zones)).ToArray();
    }
}
