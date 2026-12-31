using OrderPro.Modules.Ordering.Domain.Orders;
using OrderPro.Modules.Ordering.Domain.VendorOrders;
using OrderPro.Modules.Ordering.Application.Abstractions.Idempotency;
using OrderPro.Modules.Ordering.Application.VendorOrders.Queries.GetVendorOrders;
using OrderPro.Modules.Identity.PublicApi;
using OrderPro.Modules.Pricing.PublicApi;

namespace OrderPro.Modules.Ordering.Application.VendorOrders.Queries.GetVendorOrder;

internal sealed class GetVendorOrderQueryHandler(
    IDbConnectionFactory dbConnectionFactory,
    IPricingVendorDirectoryApi pricing,
    IIdentityUserDirectoryApi identity)
    : IQueryHandler<GetVendorOrderQuery, VendorOrderDetailResponse>
{
    public async Task<Result<VendorOrderDetailResponse>> Handle(
        GetVendorOrderQuery request,
        CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        await using DbConnection connection = await dbConnectionFactory.OpenConnectionAsync(cancellationToken);
        const string sql =
            $"""
            SELECT
                v.[Id] AS {nameof(VendorOrderRow.Id)},
                v.[OrderId] AS {nameof(VendorOrderRow.OrderId)},
                v.[VendorBranchId] AS {nameof(VendorOrderRow.VendorBranchId)},
                v.[Status] AS {nameof(VendorOrderRow.Status)},
                v.[PaymentMethodId] AS {nameof(VendorOrderRow.PaymentMethodId)},
                v.[DeliveryMethodId] AS {nameof(VendorOrderRow.DeliveryMethodId)},
                v.[Notes] AS {nameof(VendorOrderRow.Notes)},
                v.[SubtotalMinorUnits] AS {nameof(VendorOrderRow.SubtotalMinorUnits)},
                v.[DiscountMinorUnits] AS {nameof(VendorOrderRow.DiscountMinorUnits)},
                v.[TaxMinorUnits] AS {nameof(VendorOrderRow.TaxMinorUnits)},
                v.[TotalMinorUnits] AS {nameof(VendorOrderRow.TotalMinorUnits)},
                v.[CreatedAtUtc] AS {nameof(VendorOrderRow.CreatedAtUtc)},
                v.[UpdatedAtUtc] AS {nameof(VendorOrderRow.UpdatedAtUtc)},
                v.[RowVersion] AS {nameof(VendorOrderRow.RowVersion)},
                pm.[Name] AS {nameof(VendorOrderRow.PaymentMethodName)},
                dm.[Name] AS {nameof(VendorOrderRow.DeliveryMethodName)},
                o.[Status] AS {nameof(VendorOrderRow.OrderStatus)},
                o.[Currency] AS {nameof(VendorOrderRow.Currency)},
                o.[UserId] AS {nameof(VendorOrderRow.UserId)},
                o.[CustomerId] AS {nameof(VendorOrderRow.CustomerId)},
                o.[StoreId] AS {nameof(VendorOrderRow.StoreId)},
                o.[CustomerNameSnapshot] AS {nameof(VendorOrderRow.CustomerName)},
                o.[StoreNameSnapshot] AS {nameof(VendorOrderRow.StoreName)},
                o.[RecipientNameSnapshot] AS {nameof(VendorOrderRow.RecipientNameSnapshot)},
                o.[RecipientPhoneSnapshot] AS {nameof(VendorOrderRow.RecipientPhoneSnapshot)},
                o.[DeliveryAddressSnapshot] AS {nameof(VendorOrderRow.DeliveryAddressSnapshot)}
            FROM [ordering].[VendorOrders] AS v
            LEFT JOIN [ordering].[PaymentMethods] AS pm ON pm.[Id] = v.[PaymentMethodId]
            LEFT JOIN [ordering].[DeliveryMethods] AS dm ON dm.[Id] = v.[DeliveryMethodId]
            LEFT JOIN [ordering].[Orders] AS o ON o.[Id] = v.[OrderId]
            WHERE v.[Id] = @Id;

            SELECT
                l.[Id] AS {nameof(LineRow.Id)},
                l.[ProductId] AS {nameof(LineRow.ProductId)},
                l.[VendorProductId] AS {nameof(LineRow.VendorProductId)},
                l.[PriceId] AS {nameof(LineRow.PriceId)},
                l.[Quantity] AS {nameof(LineRow.Quantity)},
                l.[UnitPriceMinorUnits] AS {nameof(LineRow.UnitPriceMinorUnits)},
                l.[UnitCostMinorUnits] AS {nameof(LineRow.UnitCostMinorUnits)},
                l.[DiscountMinorUnits] AS {nameof(LineRow.DiscountMinorUnits)},
                l.[TaxPercent] AS {nameof(LineRow.TaxPercent)},
                l.[TaxMinorUnits] AS {nameof(LineRow.TaxMinorUnits)},
                l.[Currency] AS {nameof(LineRow.Currency)},
                l.[PricingSource] AS {nameof(LineRow.PricingSource)},
                l.[PricingReference] AS {nameof(LineRow.PricingReference)},
                l.[ProductNameSnapshot] AS {nameof(LineRow.ProductNameSnapshot)},
                l.[ProductSkuSnapshot] AS {nameof(LineRow.ProductSkuSnapshot)},
                l.[UnitSnapshot] AS {nameof(LineRow.UnitSnapshot)},
                l.[PricedAtUtc] AS {nameof(LineRow.PricedAtUtc)},
                l.[PriceValidFromUtc] AS {nameof(LineRow.PriceValidFromUtc)},
                l.[PriceValidUntilUtc] AS {nameof(LineRow.PriceValidUntilUtc)},
                l.[FulfilledQuantity] AS {nameof(LineRow.FulfilledQuantity)},
                l.[BackorderedQuantity] AS {nameof(LineRow.BackorderedQuantity)},
                l.[DamagedQuantity] AS {nameof(LineRow.DamagedQuantity)}
            FROM [ordering].[OrderLines] AS l
            INNER JOIN [ordering].[VendorOrders] AS v
                ON v.[OrderId] = l.[OrderId]
               AND v.[VendorBranchId] = l.[VendorBranchId]
            WHERE v.[Id] = @Id
            ORDER BY l.[Id];
            """;

        await using SqlMapper.GridReader grid = await connection.QueryMultipleAsync(
            new CommandDefinition(sql, new { request.Id }, cancellationToken: cancellationToken));

        VendorOrderRow? row = await grid.ReadSingleOrDefaultAsync<VendorOrderRow>();

        List<LineRow> lines = (await grid.ReadAsync<LineRow>()).AsList();

        if (row is null)
        {
            return Result.Failure<VendorOrderDetailResponse>(VendorOrderErrors.NotFound(request.Id));
        }

        var branches = (await pricing.LookupVendorBranchesAsync(
                row.VendorBranchId == Guid.Empty ? [] : [row.VendorBranchId],
                cancellationToken))
            .Where(item => item.Id != Guid.Empty)
            .GroupBy(item => item.Id)
            .ToDictionary(group => group.Key, group => group.First());

        string userName = string.Empty;
        if (row.UserId != Guid.Empty)
        {
            IReadOnlyDictionary<Guid, IdentityUserLookup> userMap =
                await identity.GetUsersByIdsAsync([row.UserId], cancellationToken);
            if (userMap.TryGetValue(row.UserId, out IdentityUserLookup? user))
            {
                userName = $"{user.FirstName} {user.LastName}".Trim();
            }
        }

        VendorOrderVendorBranchRef vendorBranch = branches.TryGetValue(row.VendorBranchId, out PricingVendorBranchLookup? branch)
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
