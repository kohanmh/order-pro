using OrderPro.Modules.Ordering.Application.Methods.Queries.SearchPaymentMethods;

namespace OrderPro.Modules.Ordering.Application.Methods.Queries.Persistence;

internal partial interface IOrderMethodQueryRepository
{
    Task<IReadOnlyList<SearchPaymentMethodsQueryHandler.PaymentMethodRow>> SearchPaymentAsync(string? search, bool? active, Guid[]? allowed, string? name, Guid? id, int take, CancellationToken cancellationToken);
}
