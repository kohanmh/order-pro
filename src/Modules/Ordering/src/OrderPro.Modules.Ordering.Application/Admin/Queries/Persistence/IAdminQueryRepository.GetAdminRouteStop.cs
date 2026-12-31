using OrderPro.Modules.Ordering.Application.Admin;
using OrderPro.Modules.Ordering.Application.Admin.Queries.GetAdminRouteStop;

namespace OrderPro.Modules.Ordering.Application.Admin.Queries.Persistence;

internal partial interface IAdminQueryRepository
{
    Task<GetAdminRouteStopQueryHandler.StopDetailRow?> GetAdminRouteStopAsync(Guid id, CancellationToken cancellationToken);
}
