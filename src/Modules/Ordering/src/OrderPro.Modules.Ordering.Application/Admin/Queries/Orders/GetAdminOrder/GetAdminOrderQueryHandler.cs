using OrderPro.Modules.Ordering.Application.Admin.Queries.Persistence;
using OrderPro.Modules.Ordering.Domain.Orders;
using OrderPro.Modules.Ordering.Application.Abstractions.Idempotency;
using OrderPro.Modules.Identity.PublicApi;
using OrderPro.Modules.Pricing.PublicApi;

namespace OrderPro.Modules.Ordering.Application.Admin.Queries.Orders.GetAdminOrder;

internal sealed class GetAdminOrderQueryHandler(
    IAdminQueryRepository repository,
    IIdentityUserDirectoryApi identity,
    IPricingVendorDirectoryApi pricing)
    : IQueryHandler<GetAdminOrderQuery, AdminOrderDetailResponse>
{
    public async Task<Result<AdminOrderDetailResponse>> Handle(
        GetAdminOrderQuery request,
        CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        (OrderRow? order, IReadOnlyList<LineRow> lineRows, IReadOnlyList<StatusHistoryRow> historyRows) batch = await repository.GetAdminOrderAsync(request.OrderId, cancellationToken);

        OrderRow? order = batch.order;
        IReadOnlyList<LineRow> lineRows = batch.lineRows;
        IReadOnlyList<StatusHistoryRow> historyRows = batch.historyRows;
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

    internal sealed record OrderRow(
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

    internal sealed record LineRow(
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

    internal sealed record StatusHistoryRow(
        Guid Id,
        int FromStatus,
        int ToStatus,
        DateTime OccurredAtUtc);
}
