using OrderPro.Modules.Ordering.Application.Methods.Queries.GetOrderMethod;

namespace OrderPro.Modules.Ordering.Application.Methods.Queries.Persistence;

internal partial interface IOrderMethodQueryRepository
{
    Task<GetOrderMethodQueryHandler.PaymentRow?> PaymentDetailAsync(Guid id, CancellationToken cancellationToken);
    Task<GetOrderMethodQueryHandler.DeliveryRow?> DeliveryDetailAsync(Guid id, CancellationToken cancellationToken);
}
