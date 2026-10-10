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
    IDateTimeZoneConverter zones,
    IDateTimeProvider clock)
    : IQueryHandler<GetDeliverySlotsQuery, IReadOnlyList<DeliverySlotResponse>>
{
    public async Task<Result<IReadOnlyList<DeliverySlotResponse>>> Handle(
        GetDeliverySlotsQuery request,
        CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        Result<(DateTime? From, DateTime? To)> window = DeliverySlotDateWindow.Resolve(
            request.Period,
            request.From,
            request.To,
            zones.ToLocal(clock.UtcNow));
        if (window.IsFailure)
        {
            return Result.Failure<IReadOnlyList<DeliverySlotResponse>>(window.Error);
        }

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
            WHERE (@From IS NULL OR s.ServiceDate >= @From)
              AND (@To IS NULL OR s.ServiceDate <= @To)
            ORDER BY s.ServiceDate, s.StartsAt
            """;

        (DateTime? from, DateTime? to) = window.Value;
        List<DeliverySlotRow> rows = (await connection.QueryAsync<DeliverySlotRow>(
            sql,
            new
            {
                From = from,
                To = to
            })).AsList();

        IReadOnlyDictionary<Guid, VendorBranchLookupItem> branches = await vendorBranchLookup.GetByIdsAsync(
            [.. rows.Select(row => row.VendorBranchId).Distinct()],
            request.AccessToken,
            cancellationToken);

        string searchTerm = request.SearchTerm.Trim();
        if (searchTerm.Length > 100)
        {
            searchTerm = searchTerm[..100];
        }

        IEnumerable<DeliverySlotRow> filtered = rows;
        if (searchTerm.Length > 0)
        {
            filtered = rows.Where(row =>
                branches.TryGetValue(row.VendorBranchId, out VendorBranchLookupItem? branch)
                && branch.Name.Contains(searchTerm, StringComparison.OrdinalIgnoreCase));
        }

        return filtered.Select(row => RoutingMaps.Slot(
            row,
            branches.TryGetValue(row.VendorBranchId, out VendorBranchLookupItem? branch) ? branch.Name : string.Empty,
            zones)).ToArray();
    }
}
