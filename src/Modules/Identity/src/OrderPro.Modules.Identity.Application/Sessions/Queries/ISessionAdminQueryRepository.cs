using OrderPro.Modules.Identity.Application.Session.Queries.GetIdentitySession;
using OrderPro.Modules.Identity.Application.Users.Queries.GetUser;
using OrderPro.Modules.Identity.Application.Session.Queries.GetAdminSessions;
using OrderPro.BuildingBlocks.Application.Data;
using OrderPro.Modules.Identity.Application.Devices;
using OrderPro.Modules.Identity.Application.Session.Queries.GetAdminSession;
using OrderPro.Modules.Identity.Domain.Sessions;
using OrderPro.Modules.Identity.Domain.Users.ValueObjects;

namespace OrderPro.Modules.Identity.Application.Session.Queries;

internal interface ISessionAdminQueryRepository : IQueryRepository
{
    Task<SessionAdminListRow?> GetByIdAsync(Guid id, CancellationToken cancellationToken);

    Task<(int TotalCount, IReadOnlyList<SessionPageRow> Items)> GetPageAsync(string term, int page, int pageSize, CancellationToken cancellationToken);

    Task<UserResponse?> GetSessionUserAsync(Guid userId, CancellationToken cancellationToken);

    Task<BusinessContextRow?> GetBusinessContextAsync(Guid userId, string externalSessionId, CancellationToken cancellationToken);
}
