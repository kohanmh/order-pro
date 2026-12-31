using OrderPro.Modules.Ordering.Application.Methods.Queries.GetOrderMethods;

namespace OrderPro.Modules.Ordering.Application.Methods.Queries.Persistence;

internal partial interface IOrderMethodQueryRepository
{
    Task<IReadOnlyList<GetOrderMethodsQueryHandler.PaymentRow>> PaymentListAsync(bool activeOnly, string? search, CancellationToken cancellationToken);
    Task<IReadOnlyList<GetOrderMethodsQueryHandler.DeliveryRow>> DeliveryListAsync(bool activeOnly, string? search, CancellationToken cancellationToken);
}
