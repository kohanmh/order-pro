using OrderPro.Modules.Ordering.Application.Methods.Queries.GetAllOrderMethods;

namespace OrderPro.Modules.Ordering.Application.Methods.Queries.Persistence;

internal partial interface IOrderMethodQueryRepository : IQueryRepository
{
    Task<IReadOnlyList<OrderMethodLookupResponse>> LookupAsync(string kind, string? search, CancellationToken cancellationToken);
}
