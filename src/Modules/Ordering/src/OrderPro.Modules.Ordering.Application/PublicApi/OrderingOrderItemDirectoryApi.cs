using OrderPro.BuildingBlocks.Application.Composition;
using OrderPro.Modules.Ordering.Application.Abstractions.Identity;
using MediatR;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.Ordering.Application.Admin;
using OrderPro.Modules.Ordering.Application.Admin.Queries.GetAdminOrderItems;
using OrderPro.Modules.Ordering.Application.Admin.Queries.GetAdminOrderItemsByIds;
using OrderPro.Modules.Ordering.PublicApi.OrderItems;

namespace OrderPro.Modules.Ordering.Application.PublicApi;

[ModulePublicApi(typeof(IOrderingOrderItemDirectoryApi))]
internal sealed class OrderingOrderItemDirectoryApi(ISender sender, IOrderingCaller caller) : IOrderingOrderItemDirectoryApi
{
    public Task<Result<IReadOnlyList<OrderingOrderItemDirectoryRow>>> ListForOrderAsync(Guid orderId, CancellationToken cancellationToken) =>
        ReadAsync(new GetAdminOrderItemsQuery(orderId), cancellationToken);

    public Task<Result<IReadOnlyList<OrderingOrderItemDirectoryRow>>> GetByIdsAsync(IReadOnlyList<Guid> ids, CancellationToken cancellationToken) =>
        ReadAsync(new GetAdminOrderItemsByIdsQuery(ids), cancellationToken);

    private async Task<Result<IReadOnlyList<OrderingOrderItemDirectoryRow>>> ReadAsync(
        IRequest<Result<IReadOnlyList<AdminOrderItemResponse>>> query, CancellationToken cancellationToken)
    {
        if (!caller.CanReadOrders)
        {
            return Result.Failure<IReadOnlyList<OrderingOrderItemDirectoryRow>>(Error.Forbidden("Ordering.Forbidden", "Order access required."));
        }

        Result<IReadOnlyList<AdminOrderItemResponse>> result = await sender.Send(query, cancellationToken);
        return result.IsFailure
            ? Result.Failure<IReadOnlyList<OrderingOrderItemDirectoryRow>>(result.Error)
            : Result.Success<IReadOnlyList<OrderingOrderItemDirectoryRow>>([.. result.Value.Select(row =>
                new OrderingOrderItemDirectoryRow(row.Id, row.OrderId, row.ProductId, row.ProductNameSnapshot ?? string.Empty, row.Quantity, row.UnitPriceMinorUnits))]);
    }
}