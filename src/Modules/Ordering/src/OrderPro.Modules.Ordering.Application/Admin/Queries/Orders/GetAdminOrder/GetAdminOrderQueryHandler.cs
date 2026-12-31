using OrderPro.Modules.Ordering.Domain.Orders;
using OrderPro.Modules.Ordering.Application.Abstractions.Idempotency;
using OrderPro.Modules.Identity.PublicApi;
using OrderPro.Modules.Pricing.PublicApi;

namespace OrderPro.Modules.Ordering.Application.Admin.Queries.Orders.GetAdminOrder;

internal sealed class GetAdminOrderQueryHandler(
    IDbConnectionFactory dbConnectionFactory,
    IIdentityUserDirectoryApi identity,
    IPricingVendorDirectoryApi pricing)
    : IQueryHandler<GetAdminOrderQuery, AdminOrderDetailResponse>
{
    public async Task<Result<AdminOrderDetailResponse>> Handle(
        GetAdminOrderQuery request,
        CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        await using DbConnection connection = await dbConnectionFactory.OpenConnectionAsync(cancellationToken);
        const string sql =
            $"""
            SELECT
                o.[Id]                      AS {nameof(OrderRow.Id)},
                o.[CustomerId]              AS {nameof(OrderRow.CustomerId)},
                o.[UserId]                  AS {nameof(OrderRow.UserId)},
                o.[StoreId]                 AS {nameof(OrderRow.StoreId)},
                o.[Status]                  AS {nameof(OrderRow.Status)},
                o.[SubtotalMinorUnits]      AS {nameof(OrderRow.SubtotalMinorUnits)},
                o.[DiscountMinorUnits]      AS {nameof(OrderRow.DiscountMinorUnits)},
                o.[TaxMinorUnits]           AS {nameof(OrderRow.TaxMinorUnits)},
                o.[TotalMinorUnits]         AS {nameof(OrderRow.TotalMinorUnits)},
                o.[Currency]                AS {nameof(OrderRow.Currency)},
                o.[CreatedAtUtc]            AS {nameof(OrderRow.CreatedAtUtc)},
                o.[DiscountReservationId]   AS {nameof(OrderRow.DiscountReservationId)},
                o.[RowVersion]              AS {nameof(OrderRow.RowVersion)},
                o.[CustomerNameSnapshot]    AS {nameof(OrderRow.CustomerNameSnapshot)},
                o.[StoreNameSnapshot]       AS {nameof(OrderRow.StoreNameSnapshot)},
                o.[VendorNameSnapshot]      AS {nameof(OrderRow.VendorNameSnapshot)},
                o.[RecipientNameSnapshot]   AS {nameof(OrderRow.RecipientNameSnapshot)},
                o.[RecipientPhoneSnapshot]  AS {nameof(OrderRow.RecipientPhoneSnapshot)},
                o.[DeliveryAddressSnapshot] AS {nameof(OrderRow.DeliveryAddressSnapshot)}
            FROM [ordering].Orders AS o
            WHERE o.Id = @OrderId;

            SELECT
                l.[Id]                      AS {nameof(LineRow.Id)},
                l.[ProductId]               AS {nameof(LineRow.ProductId)},
                l.[VendorProductId]         AS {nameof(LineRow.VendorProductId)},
                l.[VendorBranchId]          AS {nameof(LineRow.VendorBranchId)},
                l.[PriceId]                 AS {nameof(LineRow.PriceId)},
                l.[Quantity]                AS {nameof(LineRow.Quantity)},
                l.[UnitPriceMinorUnits]     AS {nameof(LineRow.UnitPriceMinorUnits)},
                l.[UnitCostMinorUnits]      AS {nameof(LineRow.UnitCostMinorUnits)},
                l.[DiscountMinorUnits]      AS {nameof(LineRow.DiscountMinorUnits)},
                l.[TaxPercent]              AS {nameof(LineRow.TaxPercent)},
                l.[TaxMinorUnits]           AS {nameof(LineRow.TaxMinorUnits)},
                l.[Currency]                AS {nameof(LineRow.Currency)},
                l.[PricingSource]           AS {nameof(LineRow.PricingSource)},
                l.[PricingReference]        AS {nameof(LineRow.PricingReference)},
                l.[ProductNameSnapshot]     AS {nameof(LineRow.ProductNameSnapshot)},
                l.[ProductSkuSnapshot]      AS {nameof(LineRow.ProductSkuSnapshot)},
                l.[UnitSnapshot]            AS {nameof(LineRow.UnitSnapshot)},
                l.[VendorNameSnapshot]      AS {nameof(LineRow.VendorNameSnapshot)},
                l.[PricedAtUtc]             AS {nameof(LineRow.PricedAtUtc)},
                l.[PriceValidFromUtc]       AS {nameof(LineRow.PriceValidFromUtc)},
                l.[PriceValidUntilUtc]      AS {nameof(LineRow.PriceValidUntilUtc)},
                l.[FulfilledQuantity]       AS {nameof(LineRow.FulfilledQuantity)},
                l.[BackorderedQuantity]     AS {nameof(LineRow.BackorderedQuantity)},
                l.[DamagedQuantity]         AS {nameof(LineRow.DamagedQuantity)}
            FROM [ordering].OrderLines AS l
            WHERE l.OrderId = @OrderId
            ORDER BY l.VendorBranchId, l.Id;

            SELECT
                h.[Id]                AS {nameof(StatusHistoryRow.Id)},
                h.[FromStatus]        AS {nameof(StatusHistoryRow.FromStatus)},
                h.[ToStatus]          AS {nameof(StatusHistoryRow.ToStatus)},
                h.[OccurredAtUtc]     AS {nameof(StatusHistoryRow.OccurredAtUtc)}
            FROM [ordering].OrderStatusHistory AS h
            WHERE h.OrderId = @OrderId
            ORDER BY h.OccurredAtUtc, h.Id;
            """;

        await using SqlMapper.GridReader grid = await connection.QueryMultipleAsync(new CommandDefinition(
            sql,
            new { request.OrderId }, cancellationToken: cancellationToken));

        OrderRow? order = await grid.ReadSingleOrDefaultAsync<OrderRow>();
        List<LineRow> lineRows = (await grid.ReadAsync<LineRow>()).AsList();
        List<StatusHistoryRow> historyRows = (await grid.ReadAsync<StatusHistoryRow>()).AsList();
        AdminOrderStatusHistoryResponse[] history =
        [
            .. historyRows.Select(row => new AdminOrderStatusHistoryResponse(
                row.Id,
                OrderStatusParser.ToWire(row.FromStatus),
                OrderStatusParser.ToWire(row.ToStatus),
                row.OccurredAtUtc))
        ];

        if (order is null)
        {
            return Result.Failure<AdminOrderDetailResponse>(OrderErrors.NotFound(request.OrderId));
        }

        string userName = string.Empty;
        if (order.UserId != Guid.Empty)
        {
            IReadOnlyDictionary<Guid, IdentityUserLookup> userMap =
                await identity.GetUsersByIdsAsync([order.UserId], cancellationToken);
            if (userMap.TryGetValue(order.UserId, out IdentityUserLookup? user))
            {
                userName = $"{user.FirstName} {user.LastName}".Trim();
            }
        }

        Guid[] branchIds =
        [
            .. lineRows
                .Where(line => line.VendorBranchId is Guid id && id != Guid.Empty)
                .Select(line => line.VendorBranchId!.Value)
                .Distinct()
        ];
        Dictionary<Guid, PricingVendorBranchLookup> branches = branchIds.Length == 0
            ? []
            : (await pricing.LookupVendorBranchesAsync(branchIds, cancellationToken))
                .Where(item => item.Id != Guid.Empty)
                .GroupBy(item => item.Id)
                .ToDictionary(group => group.Key, group => group.First());

        List<AdminOrderVendorGroupResponse> orderLines = [.. lineRows
            .GroupBy(line => VendorKey(line, branches))
            .Select(group =>
            {
                LineRow first = group.First();
                Guid vendorId = ResolveVendorId(first, branches);
                string vendorName = group
                    .Select(line => line.VendorNameSnapshot)
                    .FirstOrDefault(name => !string.IsNullOrWhiteSpace(name))
                    ?? LookupVendorName(first, branches)
                    ?? order.VendorNameSnapshot
                    ?? string.Empty;

                return new AdminOrderVendorGroupResponse(
                    new AdminOrderNamedRef(vendorId, vendorName),
                    [.. group.Select(line => MapLine(line, branches))]);
            })];

        AdminOrderNamedRef? store = order.StoreId is Guid storeId && storeId != Guid.Empty
            ? new AdminOrderNamedRef(storeId, order.StoreNameSnapshot ?? string.Empty)
            : null;

        return new AdminOrderDetailResponse(
            order.Id,
            OrderStatusParser.ToWire(order.Status),
            order.SubtotalMinorUnits,
            order.DiscountMinorUnits,
            order.TaxMinorUnits,
            order.TotalMinorUnits,
            order.Currency,
            order.CreatedAtUtc,
            order.DiscountReservationId,
            RowVersionParser.ToBase64(order.RowVersion),
            new AdminOrderNamedRef(order.UserId, userName),
            new AdminOrderNamedRef(order.CustomerId, order.CustomerNameSnapshot ?? string.Empty),
            store,
            new AdminOrderRecipientResponse(
                order.RecipientNameSnapshot ?? string.Empty,
                order.RecipientPhoneSnapshot ?? string.Empty,
                order.DeliveryAddressSnapshot ?? string.Empty),
            orderLines,
            history);
    }

    private static Guid VendorKey(LineRow line, Dictionary<Guid, PricingVendorBranchLookup> branches)
    {
        Guid vendorId = ResolveVendorId(line, branches);
        return vendorId != Guid.Empty ? vendorId : line.VendorBranchId ?? Guid.Empty;
    }

    private static Guid ResolveVendorId(LineRow line, Dictionary<Guid, PricingVendorBranchLookup> branches) =>
        line.VendorBranchId is Guid branchId
        && branches.TryGetValue(branchId, out PricingVendorBranchLookup? branch)
            ? branch.VendorId
            : Guid.Empty;

    private static string? LookupVendorName(LineRow line, Dictionary<Guid, PricingVendorBranchLookup> branches) =>
        line.VendorBranchId is Guid branchId
        && branches.TryGetValue(branchId, out PricingVendorBranchLookup? branch)
        && !string.IsNullOrWhiteSpace(branch.VendorName)
            ? branch.VendorName
            : null;

    private static AdminOrderLineResponse MapLine(
        LineRow line,
        Dictionary<Guid, PricingVendorBranchLookup> branches)
    {
        AdminOrderNamedRef? vendorBranch = null;
        if (line.VendorBranchId is Guid branchId && branchId != Guid.Empty)
        {
            string branchName = branches.TryGetValue(branchId, out PricingVendorBranchLookup? branch)
                ? branch.Name
                : string.Empty;
            vendorBranch = new AdminOrderNamedRef(branchId, branchName);
        }

        return new AdminOrderLineResponse(
            line.Id,
            line.VendorProductId,
            line.PriceId,
            new AdminOrderProductRef(
                line.ProductId,
                line.ProductNameSnapshot ?? string.Empty,
                line.ProductSkuSnapshot ?? string.Empty,
                line.UnitSnapshot ?? string.Empty),
            vendorBranch,
            line.Quantity,
            line.UnitPriceMinorUnits,
            line.UnitCostMinorUnits,
            line.DiscountMinorUnits,
            line.TaxPercent,
            line.TaxMinorUnits,
            line.Currency,
            line.PricingSource ?? string.Empty,
            line.PricingReference ?? string.Empty,
            line.PricedAtUtc,
            line.PriceValidFromUtc,
            line.PriceValidUntilUtc,
            line.FulfilledQuantity,
            line.BackorderedQuantity,
            line.DamagedQuantity);
    }

    private sealed record OrderRow(
        Guid Id,
        Guid CustomerId,
        Guid UserId,
        Guid? StoreId,
        int Status,
        long SubtotalMinorUnits,
        long DiscountMinorUnits,
        long TaxMinorUnits,
        long TotalMinorUnits,
        string Currency,
        DateTime CreatedAtUtc,
        Guid? DiscountReservationId,
        byte[] RowVersion,
        string? CustomerNameSnapshot,
        string? StoreNameSnapshot,
        string? VendorNameSnapshot,
        string? RecipientNameSnapshot,
        string? RecipientPhoneSnapshot,
        string? DeliveryAddressSnapshot);

    private sealed record LineRow(
        Guid Id,
        Guid ProductId,
        Guid VendorProductId,
        Guid? VendorBranchId,
        Guid PriceId,
        int Quantity,
        long UnitPriceMinorUnits,
        long UnitCostMinorUnits,
        long DiscountMinorUnits,
        decimal TaxPercent,
        long TaxMinorUnits,
        string Currency,
        string? PricingSource,
        string? PricingReference,
        string? ProductNameSnapshot,
        string? ProductSkuSnapshot,
        string? UnitSnapshot,
        string? VendorNameSnapshot,
        DateTime PricedAtUtc,
        DateTime PriceValidFromUtc,
        DateTime? PriceValidUntilUtc,
        int FulfilledQuantity,
        int BackorderedQuantity,
        int DamagedQuantity);

    private sealed record StatusHistoryRow(
        Guid Id,
        int FromStatus,
        int ToStatus,
        DateTime OccurredAtUtc);
}
