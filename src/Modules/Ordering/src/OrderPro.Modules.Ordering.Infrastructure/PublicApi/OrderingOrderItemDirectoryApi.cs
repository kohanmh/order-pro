using MediatR;
using Microsoft.AspNetCore.Http;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.BuildingBlocks.Infrastructure.Authentication;
using OrderPro.Modules.Ordering.Application.Admin;
using OrderPro.Modules.Ordering.Application.Admin.Queries.GetAdminOrderItems;
using OrderPro.Modules.Ordering.Application.Admin.Queries.GetAdminOrderItemsByIds;
using OrderPro.Modules.Ordering.PublicApi.OrderItems;

namespace OrderPro.Modules.Ordering.Infrastructure.PublicApi;

internal sealed class OrderingOrderItemDirectoryApi(ISender sender, IHttpContextAccessor context) : IOrderingOrderItemDirectoryApi
{
    public Task<Result<IReadOnlyList<OrderingOrderItemDirectoryRow>>> ListForOrderAsync(Guid orderId, CancellationToken cancellationToken) =>
        ReadAsync(new GetAdminOrderItemsQuery(orderId), cancellationToken);

    public Task<Result<IReadOnlyList<OrderingOrderItemDirectoryRow>>> GetByIdsAsync(IReadOnlyList<Guid> ids, CancellationToken cancellationToken) =>
        ReadAsync(new GetAdminOrderItemsByIdsQuery(ids), cancellationToken);

    private async Task<Result<IReadOnlyList<OrderingOrderItemDirectoryRow>>> ReadAsync(
        IRequest<Result<IReadOnlyList<AdminOrderItemResponse>>> query, CancellationToken cancellationToken)
    {
        if (context.HttpContext?.User is not { Identity.IsAuthenticated: true } user || !user.GetPermissions().Contains("orders-read"))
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