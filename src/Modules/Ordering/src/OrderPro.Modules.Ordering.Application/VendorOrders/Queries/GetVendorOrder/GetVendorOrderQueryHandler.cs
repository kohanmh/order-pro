using OrderPro.Modules.Ordering.Domain;
using OrderPro.Modules.Ordering.Domain.Orders;
using OrderPro.Modules.Ordering.Domain.VendorOrders;
using System.Data.Common;
using Dapper;
using OrderPro.BuildingBlocks.Application.Data;
using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.Ordering.Application.Abstractions.Idempotency;
using OrderPro.Modules.Ordering.Application.Abstractions.Identity;
using OrderPro.Modules.Ordering.Application.Abstractions.Pricing;
using OrderPro.Modules.Ordering.Application.VendorOrders.Queries.GetVendorOrders;

namespace OrderPro.Modules.Ordering.Application.VendorOrders.Queries.GetVendorOrder;

internal sealed class GetVendorOrderQueryHandler(
    IDbConnectionFactory dbConnectionFactory,
    IVendorBranchLookupClient vendorBranchLookup,
    IUserDirectoryClient users)
    : IQueryHandler<GetVendorOrderQuery, VendorOrderDetailResponse>
{
    public async Task<Result<VendorOrderDetailResponse>> Handle(
        GetVendorOrderQuery request,
        CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        await using DbConnection connection = await dbConnectionFactory.OpenConnectionAsync(cancellationToken);
        const string sql =
            """
            SELECT
                v.Id,
                v.OrderId,
                v.VendorBranchId,
                v.Status,
                v.PaymentMethodId,
                v.DeliveryMethodId,
                v.Notes,
                v.SubtotalMinorUnits,
                v.DiscountMinorUnits,
                v.TaxMinorUnits,
                v.TotalMinorUnits,
                v.CreatedAtUtc,
                v.UpdatedAtUtc,
                v.RowVersion,
                pm.Name AS PaymentMethodName,
                dm.Name AS DeliveryMethodName,
                o.Status AS OrderStatus,
                o.Currency,
                o.UserId,
                o.CustomerId,
                o.StoreId,
                o.CustomerNameSnapshot AS CustomerName,
                o.StoreNameSnapshot AS StoreName,
                o.RecipientNameSnapshot,
                o.RecipientPhoneSnapshot,
                o.DeliveryAddressSnapshot
            FROM [ordering].VendorOrders AS v
            LEFT JOIN [ordering].PaymentMethods AS pm ON pm.Id = v.PaymentMethodId
            LEFT JOIN [ordering].DeliveryMethods AS dm ON dm.Id = v.DeliveryMethodId
            LEFT JOIN [ordering].Orders AS o ON o.Id = v.OrderId
            WHERE v.Id = @Id;

            SELECT
                l.Id,
                l.ProductId,
                l.VendorProductId,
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
                l.PricedAtUtc,
                l.PriceValidFromUtc,
                l.PriceValidUntilUtc,
                l.FulfilledQuantity,
                l.BackorderedQuantity,
                l.DamagedQuantity
            FROM [ordering].OrderLines AS l
            INNER JOIN [ordering].VendorOrders AS v
                ON v.OrderId = l.OrderId
               AND v.VendorBranchId = l.VendorBranchId
            WHERE v.Id = @Id
            ORDER BY l.Id;
            """;

        await using SqlMapper.GridReader grid = await connection.QueryMultipleAsync(new CommandDefinition(sql, new { request.Id }, cancellationToken: cancellationToken));
        VendorOrderRow? row = await grid.ReadSingleOrDefaultAsync<VendorOrderRow>();
        List<LineRow> lines = (await grid.ReadAsync<LineRow>()).AsList();
        if (row is null)
        {
            return Result.Failure<VendorOrderDetailResponse>(VendorOrderErrors.NotFound(request.Id));
        }

        IReadOnlyDictionary<Guid, VendorBranchLookupItem> branches = await vendorBranchLookup.GetByIdsAsync(
            [row.VendorBranchId],
            request.AccessToken,
            cancellationToken);

        string userName = string.Empty;
        if (row.UserId != Guid.Empty)
        {
            IReadOnlyDictionary<Guid, UserDirectoryItem> userMap =
                await users.GetByIdsAsync([row.UserId], request.AccessToken, cancellationToken);
            if (userMap.TryGetValue(row.UserId, out UserDirectoryItem? user))
            {
                userName = $"{user.FirstName} {user.LastName}".Trim();
            }
        }

        VendorOrderVendorBranchRef vendorBranch = branches.TryGetValue(row.VendorBranchId, out VendorBranchLookupItem? branch)
            ? new VendorOrderVendorBranchRef(
                branch.Id,
                branch.Name,
                new VendorOrderNamedRef(branch.VendorId, branch.VendorName))
            : new VendorOrderVendorBranchRef(row.VendorBranchId, string.Empty, null);

        return new VendorOrderDetailResponse(
            row.Id,
            OrderingStatusDisplay.VendorOrder(row.Status),
            row.SubtotalMinorUnits,
            row.DiscountMinorUnits,
            row.TaxMinorUnits,
            row.TotalMinorUnits,
            row.Notes,
            RowVersionParser.ToBase64(row.RowVersion),
            row.CreatedAtUtc,
            row.UpdatedAtUtc,
            new VendorOrderOrderRef(
                row.OrderId,
                OrderStatusParser.ToWire(row.OrderStatus),
                row.Currency ?? string.Empty),
            vendorBranch,
            new VendorOrderNamedRef(row.PaymentMethodId, row.PaymentMethodName ?? string.Empty),
            new VendorOrderNamedRef(row.DeliveryMethodId, row.DeliveryMethodName ?? string.Empty),
            new VendorOrderNamedRef(row.UserId, userName),
            new VendorOrderNamedRef(row.CustomerId, row.CustomerName ?? string.Empty),
            NamedOrNull(row.StoreId, row.StoreName),
            new VendorOrderRecipientResponse(
                row.RecipientNameSnapshot ?? string.Empty,
                row.RecipientPhoneSnapshot ?? string.Empty,
                row.DeliveryAddressSnapshot ?? string.Empty),
            [.. lines.Select(MapLine)]);
    }

    private static VendorOrderNamedRef? NamedOrNull(Guid? id, string? name) =>
        id is Guid value && value != Guid.Empty
            ? new VendorOrderNamedRef(value, name ?? string.Empty)
            : null;

    private static VendorOrderLineDetailResponse MapLine(LineRow line) =>
        new(
            line.Id,
            line.VendorProductId,
            line.PriceId,
            new VendorOrderProductRef(
                line.ProductId,
                line.ProductNameSnapshot ?? string.Empty,
                line.ProductSkuSnapshot ?? string.Empty,
                line.UnitSnapshot ?? string.Empty),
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

    private sealed record VendorOrderRow(
        Guid Id,
        Guid OrderId,
        Guid VendorBranchId,
        string Status,
        Guid PaymentMethodId,
        Guid DeliveryMethodId,
        string Notes,
        long SubtotalMinorUnits,
        long DiscountMinorUnits,
        long TaxMinorUnits,
        long TotalMinorUnits,
        DateTime CreatedAtUtc,
        DateTime UpdatedAtUtc,
        byte[] RowVersion,
        string? PaymentMethodName,
        string? DeliveryMethodName,
        int OrderStatus,
        string? Currency,
        Guid UserId,
        Guid CustomerId,
        Guid? StoreId,
        string? CustomerName,
        string? StoreName,
        string? RecipientNameSnapshot,
        string? RecipientPhoneSnapshot,
        string? DeliveryAddressSnapshot);

    private sealed record LineRow(
        Guid Id,
        Guid ProductId,
        Guid VendorProductId,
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
        DateTime PricedAtUtc,
        DateTime PriceValidFromUtc,
        DateTime? PriceValidUntilUtc,
        int FulfilledQuantity,
        int BackorderedQuantity,
        int DamagedQuantity);
}
