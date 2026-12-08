using OrderPro.Modules.Ordering.Domain.Orders;
using OrderPro.Modules.Ordering.Domain.Orders.OrderStatusHistories;
using System.Data.Common;
using Dapper;
using OrderPro.BuildingBlocks.Application.Data;
using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.Ordering.Application.Abstractions.Idempotency;
using OrderPro.Modules.Ordering.Application.Abstractions.Identity;
using OrderPro.Modules.Ordering.Application.Abstractions.Pricing;
using OrderPro.Modules.Ordering.Application.Admin;

namespace OrderPro.Modules.Ordering.Application.Admin.Queries.Orders.GetAdminOrder;

internal sealed class GetAdminOrderQueryHandler(
    IDbConnectionFactory dbConnectionFactory,
    IUserDirectoryClient users,
    IVendorBranchLookupClient vendorBranches)
    : IQueryHandler<GetAdminOrderQuery, AdminOrderDetailResponse>
{
    public async Task<Result<AdminOrderDetailResponse>> Handle(
        GetAdminOrderQuery request,
        CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        await using DbConnection connection = await dbConnectionFactory.OpenConnectionAsync(cancellationToken);
        const string sql =
            """
            SELECT
                o.Id,
                o.CustomerId,
                o.UserId,
                o.StoreId,
                o.Status,
                o.SubtotalMinorUnits,
                o.DiscountMinorUnits,
                o.TaxMinorUnits,
                o.TotalMinorUnits,
                o.Currency,
                o.CreatedAtUtc,
                o.DiscountReservationId,
                o.RowVersion,
                o.CustomerNameSnapshot,
                o.StoreNameSnapshot,
                o.VendorNameSnapshot,
                o.RecipientNameSnapshot,
                o.RecipientPhoneSnapshot,
                o.DeliveryAddressSnapshot
            FROM [ordering].Orders AS o
            WHERE o.Id = @OrderId;

            SELECT
                l.Id,
                l.ProductId,
                l.VendorProductId,
                l.VendorBranchId,
                l.PriceId,
                l.Quantity,
                l.UnitPriceMinorUnits,
                l.UnitCostMinorUnits,
                l.DiscountMinorUnits,
                l.TaxPercent,
                l.TaxMinorUnits,
                l.Currency,
                l.PricingSource,
                l.PricingReference,
                l.ProductNameSnapshot,
                l.ProductSkuSnapshot,
                l.UnitSnapshot,
                l.VendorNameSnapshot,
                l.PricedAtUtc,
                l.PriceValidFromUtc,
                l.PriceValidUntilUtc,
                l.FulfilledQuantity,
                l.BackorderedQuantity,
                l.DamagedQuantity
            FROM [ordering].OrderLines AS l
            WHERE l.OrderId = @OrderId
            ORDER BY l.VendorBranchId, l.Id;

            SELECT
                h.Id,
                h.FromStatus,
                h.ToStatus,
                h.OccurredAtUtc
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
            IReadOnlyDictionary<Guid, UserDirectoryItem> userMap =
                await users.GetByIdsAsync([order.UserId], request.AccessToken, cancellationToken);
            if (userMap.TryGetValue(order.UserId, out UserDirectoryItem? user))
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
        IReadOnlyDictionary<Guid, VendorBranchLookupItem> branches =
            await vendorBranches.GetByIdsAsync(branchIds, request.AccessToken, cancellationToken);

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

    private static Guid VendorKey(LineRow line, IReadOnlyDictionary<Guid, VendorBranchLookupItem> branches)
    {
        Guid vendorId = ResolveVendorId(line, branches);
        return vendorId != Guid.Empty ? vendorId : line.VendorBranchId ?? Guid.Empty;
    }

    private static Guid ResolveVendorId(LineRow line, IReadOnlyDictionary<Guid, VendorBranchLookupItem> branches) =>
        line.VendorBranchId is Guid branchId
        && branches.TryGetValue(branchId, out VendorBranchLookupItem? branch)
            ? branch.VendorId
            : Guid.Empty;

    private static string? LookupVendorName(LineRow line, IReadOnlyDictionary<Guid, VendorBranchLookupItem> branches) =>
        line.VendorBranchId is Guid branchId
        && branches.TryGetValue(branchId, out VendorBranchLookupItem? branch)
        && !string.IsNullOrWhiteSpace(branch.VendorName)
            ? branch.VendorName
            : null;

    private static AdminOrderLineResponse MapLine(
        LineRow line,
        IReadOnlyDictionary<Guid, VendorBranchLookupItem> branches)
    {
        AdminOrderNamedRef? vendorBranch = null;
        if (line.VendorBranchId is Guid branchId && branchId != Guid.Empty)
        {
            string branchName = branches.TryGetValue(branchId, out VendorBranchLookupItem? branch)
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
