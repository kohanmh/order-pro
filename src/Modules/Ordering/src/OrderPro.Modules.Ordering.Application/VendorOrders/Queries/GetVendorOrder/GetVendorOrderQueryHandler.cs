using OrderPro.Modules.Ordering.Application.VendorOrders.Queries.Persistence;
using OrderPro.Modules.Ordering.Domain.Orders;
using OrderPro.Modules.Ordering.Domain.VendorOrders;
using OrderPro.Modules.Ordering.Application.Abstractions.Idempotency;
using OrderPro.Modules.Ordering.Application.VendorOrders.Queries.GetVendorOrders;
using OrderPro.Modules.Identity.PublicApi;
using OrderPro.Modules.Pricing.PublicApi;

namespace OrderPro.Modules.Ordering.Application.VendorOrders.Queries.GetVendorOrder;

internal sealed class GetVendorOrderQueryHandler(
    IVendorOrdersQueryRepository repository,
    IPricingVendorDirectoryApi pricing,
    IIdentityUserDirectoryApi identity)
    : IQueryHandler<GetVendorOrderQuery, VendorOrderDetailResponse>
{
    public async Task<Result<VendorOrderDetailResponse>> Handle(
        GetVendorOrderQuery request,
        CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        (VendorOrderRow? row, IReadOnlyList<LineRow> lines) batch = await repository.GetVendorOrderAsync(request.Id, cancellationToken);

        VendorOrderRow? row = batch.row;

        IReadOnlyList<LineRow> lines = batch.lines;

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

    internal sealed record VendorOrderRow(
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

    internal sealed record LineRow(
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
