using OrderPro.Modules.Ordering.Application.Orders.Queries.Persistence;
using OrderPro.Modules.Ordering.Domain.Orders;
using OrderPro.Modules.Identity.PublicApi;
using OrderPro.Modules.Customers.PublicApi;

namespace OrderPro.Modules.Ordering.Application.Orders.Queries.GetOrder;

internal sealed class GetOrderQueryHandler(
    IOrdersQueryRepository repository,
    IIdentityUserDirectoryApi identity,
    ICustomerStoreAccessApi customers)
    : IQueryHandler<GetOrderQuery, OrderResponse>
{
    public async Task<Result<OrderResponse>> Handle(GetOrderQuery request, CancellationToken cancellationToken)
    {
        if (request.ActorUserId == Guid.Empty)
        {
            return Result.Failure<OrderResponse>(OrderingErrors.ActorRequired);
        }

        if (request.OrderId == Guid.Empty)
        {
            return Result.Failure<OrderResponse>(OrderErrors.NotFound(request.OrderId));
        }

        if (!request.CustomerId.HasValue || request.CustomerId == Guid.Empty)
        {
            return Result.Failure<OrderResponse>(OrderErrors.CustomerRequired);
        }

        if (!request.StoreId.HasValue || request.StoreId == Guid.Empty)
        {
            return Result.Failure<OrderResponse>(OrderErrors.StoreRequired);
        }

        if (!request.FilterByCreator && !await customers.CanAccessStoreOrderHistoryAsync(
                request.ActorUserId, request.CustomerId.Value, request.StoreId.Value, cancellationToken))
        {
            return Result.Failure<OrderResponse>(OrderErrors.NotFound(request.OrderId));
        }

        (OrderRow? Header, IReadOnlyList<OrderLineRow> Lines, VendorNamesRow? Vendor, IReadOnlyList<StatusLogRow> Logs) batch = await repository.GetOrderAsync(request, cancellationToken);

        OrderRow? order = batch.Header;

        if (order is null)
        {
            return Result.Failure<OrderResponse>(OrderErrors.NotFound(request.OrderId));
        }

        IReadOnlyList<OrderLineRow> lines = batch.Lines;
        VendorNamesRow? vendor = batch.Vendor;
        IReadOnlyList<StatusLogRow> logRows = batch.Logs;
        OrderStatusLogResponse[] logs =
        [
            .. logRows.Select(log => new OrderStatusLogResponse(
                OrderStatusParser.ToWire(log.FromStatus),
                OrderStatusParser.ToWire(log.ToStatus),
                log.OccurredAtUtc))
        ];

        OrderCreatorResponse? creator = await LoadCreatorAsync(order, cancellationToken);

        return OrderResponseFactory.Create(
            order,
            lines.Select(OrderResponseFactory.MapLine).ToArray(),
            vendor?.PaymentMethodName ?? string.Empty,
            vendor?.DeliveryMethodName ?? string.Empty,
            vendor?.Notes ?? string.Empty,
            logs,
            creator);
    }

    private async Task<OrderCreatorResponse?> LoadCreatorAsync(
        OrderRow order,
        CancellationToken cancellationToken)
    {
        Guid creatorId = OrderResponseFactory.ResolveCreatorUserId(order);
        if (creatorId == Guid.Empty)
        {
            return null;
        }

        IReadOnlyDictionary<Guid, IdentityUserLookup> usersMap =
            await identity.GetUsersByIdsAsync([creatorId], cancellationToken);
        if (!usersMap.TryGetValue(creatorId, out IdentityUserLookup? user))
        {
            return new OrderCreatorResponse(creatorId, string.Empty);
        }

        string fullName = $"{user.FirstName} {user.LastName}".Trim();
        return new OrderCreatorResponse(creatorId, fullName);
    }

    internal sealed record VendorNamesRow(string PaymentMethodName, string DeliveryMethodName, string Notes);

    internal sealed record StatusLogRow(int FromStatus, int ToStatus, DateTime OccurredAtUtc);
}
