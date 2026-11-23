using OrderPro.Modules.Identity.Application.Session.Queries.GetAdminSessions;

namespace OrderPro.Modules.Identity.Application.Session.Queries.GetAdminSession;

public sealed record GetAdminSessionQuery(Guid Id) : IQuery<SessionAdminItemResponse>;
