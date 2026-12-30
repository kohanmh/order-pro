using System.Data.Common;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage;
using Microsoft.Extensions.Configuration;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.Catalog.PublicApi;
using OrderPro.Modules.Inventory.PublicApi;
using OrderPro.Modules.Ordering.Application.Abstractions.Inventory;
using OrderPro.Modules.Ordering.Domain.Orders;
using OrderPro.Modules.Ordering.Domain.Orders.OrderLines;
using OrderPro.Modules.Ordering.Infrastructure.Database;

namespace OrderPro.Modules.Ordering.Infrastructure.Inventory;

internal sealed class OrderStockReservationCoordinator(
    OrderingDbContext orderingDbContext,
    IDistributorStockReservationApi reservationApi,
    ICatalogApi catalog,
    IConfiguration configuration) : IOrderStockReservationCoordinator
{
    public bool IsDistributorAtomicReservationEnabled =>
        configuration.GetValue("Inventory:DistributorAtomicReservationEnabled", false);

    public async Task<Result> ReserveAsync(
        Order order,
        IReadOnlyList<OrderPro.Modules.Ordering.Domain.VendorOrders.VendorOrder> vendorOrders,
        CancellationToken cancellationToken)
    {
        DbTransaction transaction = RequireTransaction();
        var vendorOrderIds = vendorOrders.ToDictionary(x => x.VendorBranchId, x => x.Id);
        Guid[] productIds = [.. order.Lines.Select(line => line.ProductId).Distinct()];
        Result<IReadOnlyList<CatalogProductLookupItem>> products =
            await catalog.LookupProductsResultAsync(productIds, cancellationToken);
        if (products.IsFailure)
        {
            return Result.Failure(products.Error);
        }

        var vendors = products.Value
            .Where(item => item.VendorId is Guid vendorId && vendorId != Guid.Empty)
            .ToDictionary(item => item.Id, item => item.VendorId!.Value);

        var groups = new List<DistributorOrderStockGroup>();
        foreach (IGrouping<Guid?, OrderLine> group in order.Lines.GroupBy(line => line.VendorBranchId))
        {
            if (group.Key is not Guid branchId || !vendorOrderIds.TryGetValue(branchId, out Guid vendorOrderId))
            {
                return Result.Failure(OrderErrors.NotFound(order.Id));
            }

            if (group.Any(line => !vendors.ContainsKey(line.ProductId)))
            {
                return Result.Failure(Error.Conflict("Inventory.InvalidOffer", "عرضه کالا معتبر نیست."));
            }

            Guid vendorId = vendors[group.First().ProductId];
            if (group.Any(line => vendors[line.ProductId] != vendorId))
            {
                return Result.Failure(Error.Conflict("Inventory.InvalidOffer", "عرضه کالا معتبر نیست."));
            }

            groups.Add(new DistributorOrderStockGroup(
                vendorOrderId,
                vendorId,
                branchId,
                [
                    .. group.Select(line => new DistributorOrderStockLine(
                        line.Id,
                        line.ProductId,
                        line.VendorProductId,
                        line.Quantity,
                        string.Equals(line.PricingSource, "volume_gift", StringComparison.OrdinalIgnoreCase)))
                ]));
        }

        return await reservationApi.ReserveAsync(
            transaction,
            new ReserveDistributorStockRequest(
                order.Id,
                order.CustomerId,
                order.StoreId.GetValueOrDefault(),
                groups),
            cancellationToken);
    }

    public Task<Result> CancelBeforeDispatchAsync(
        Guid orderId,
        Guid? vendorOrderId,
        string reasonCode,
        string idempotencyKey,
        CancellationToken cancellationToken) =>
        reservationApi.CancelBeforeDispatchAsync(
            RequireTransaction(),
            new CancelDistributorStockRequest(orderId, vendorOrderId, reasonCode, idempotencyKey),
            cancellationToken);

    public Task<Result> MarkReadyToSendAsync(Guid orderId, CancellationToken cancellationToken) =>
        reservationApi.MarkReadyToSendAsync(RequireTransaction(), orderId, cancellationToken);

    public Task<bool> HasDistributorReservationAsync(Guid orderId, CancellationToken cancellationToken) =>
        reservationApi.HasDistributorReservationAsync(orderId, cancellationToken);

    private DbTransaction RequireTransaction()
    {
        IDbContextTransaction? current = orderingDbContext.Database.CurrentTransaction;
        if (current is null)
        {
            throw new InvalidOperationException("Ordering.TransactionRequired");
        }

        return current.GetDbTransaction();
    }
}
