using OrderPro.Modules.Ordering.Application.Methods.Queries.SearchDeliveryMethods;

namespace OrderPro.Modules.Ordering.Application.Methods.Queries.Persistence;

internal partial interface IOrderMethodQueryRepository
{
    Task<IReadOnlyList<SearchDeliveryMethodsQueryHandler.DeliveryMethodRow>> SearchDeliveryAsync(string? search, bool? active, Guid[]? allowed, string? name, Guid? id, int take, CancellationToken cancellationToken);
}
