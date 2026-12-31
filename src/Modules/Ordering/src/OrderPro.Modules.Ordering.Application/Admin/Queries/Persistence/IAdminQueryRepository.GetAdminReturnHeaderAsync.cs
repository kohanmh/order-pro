using OrderPro.Modules.Ordering.Application.Admin;
using OrderPro.Modules.Ordering.Application.Admin.Queries.GetAdminReturn;

namespace OrderPro.Modules.Ordering.Application.Admin.Queries.Persistence;

internal partial interface IAdminQueryRepository
{
    Task<GetAdminReturnQueryHandler.ReturnRow?> GetAdminReturnHeaderAsync(Guid returnId, CancellationToken cancellationToken);
}
