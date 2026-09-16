using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.Ordering.Domain.Orders;
using OrderPro.Modules.Ordering.Domain.Routing;
using OrderPro.Modules.Ordering.Domain.VendorOrders;

namespace OrderPro.Modules.Ordering.Application.Routing;

internal static class RouteOrderLoader
{
    public static async Task<Result<Order>> LoadAsync(
        IOrderRepository orders,
        IVendorOrderRepository vendorOrders,
        Guid orderId,
        Guid branchId,
        CancellationToken cancellationToken)
    {
        Order? order = await orders.GetAsync(orderId, cancellationToken);
        if (order is null)
        {
            return Result.Failure<Order>(OrderErrors.NotFound(orderId));
        }

        IReadOnlyList<VendorOrder> branches = await vendorOrders.ListAsync(
            orderId,
            branchId,
            null,
            cancellationToken);
        VendorOrderStatus? branchStatus = branches.Count == 1 ? branches[0].Status : null;
        Result loadable = RouteAssignmentPolicy.EnsureOrderCanBeLoaded(
            order.Status,
            branchStatus,
            order.DeliveryAddressSnapshot);
        return loadable.IsFailure ? Result.Failure<Order>(loadable.Error) : order;
    }
}
