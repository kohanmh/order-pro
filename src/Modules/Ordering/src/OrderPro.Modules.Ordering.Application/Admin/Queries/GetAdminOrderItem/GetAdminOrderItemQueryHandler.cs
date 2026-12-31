using OrderPro.Modules.Ordering.Application.Admin.Queries.Persistence;
using OrderPro.Modules.Ordering.Domain.Orders;
using OrderPro.BuildingBlocks.Application.Messaging;

namespace OrderPro.Modules.Ordering.Application.Admin.Queries.GetAdminOrderItem;

internal sealed class GetAdminOrderItemQueryHandler(IAdminQueryRepository repository)
    : IQueryHandler<GetAdminOrderItemQuery, AdminOrderItemResponse>
{
    public async Task<Result<AdminOrderItemResponse>> Handle(
        GetAdminOrderItemQuery request,
        CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        AdminOrderItemResponse? row = await repository.GetAdminOrderItemAsync(request.OrderItemId, cancellationToken);

        return row is null
            ? Result.Failure<AdminOrderItemResponse>(OrderErrors.ItemNotFound(request.OrderItemId))
            : row;
    }
}
