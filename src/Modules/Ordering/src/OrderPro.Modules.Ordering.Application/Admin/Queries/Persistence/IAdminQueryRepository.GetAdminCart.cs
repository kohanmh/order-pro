using OrderPro.Modules.Ordering.Application.Admin;
using OrderPro.Modules.Ordering.Application.Admin.Queries.GetAdminCart;


namespace OrderPro.Modules.Ordering.Application.Admin.Queries.Persistence;

internal partial interface IAdminQueryRepository
{
    Task<(GetAdminCartQueryHandler.CartRow? cart, IReadOnlyList<GetAdminCartQueryHandler.ItemRow> itemRows)> GetAdminCartAsync(Guid id, CancellationToken cancellationToken);
}
