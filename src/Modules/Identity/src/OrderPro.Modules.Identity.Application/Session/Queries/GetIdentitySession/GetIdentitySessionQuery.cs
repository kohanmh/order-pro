using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.Modules.Identity.Application.Users.Queries.GetUser;

namespace OrderPro.Modules.Identity.Application.Session.Queries.GetIdentitySession;

public sealed record IdentitySessionResponse(
    UserResponse CurrentUser,
    IReadOnlyList<string> Permissions,
    IReadOnlyDictionary<string, string> Settings);

public sealed record GetIdentitySessionQuery(Guid UserId, IReadOnlyList<string> Permissions)
    : IQuery<IdentitySessionResponse>;
