using OrderPro.Modules.Ordering.Application.Admin;
using OrderPro.Modules.Ordering.Application.Admin.Queries.GetAdminReturn;

namespace OrderPro.Modules.Ordering.Application.Admin.Queries.Persistence;

internal partial interface IAdminQueryRepository
{
    Task<IReadOnlyList<AdminReturnLineResponse>> GetAdminReturnLinesAsync(Guid returnId, CancellationToken cancellationToken);
}
