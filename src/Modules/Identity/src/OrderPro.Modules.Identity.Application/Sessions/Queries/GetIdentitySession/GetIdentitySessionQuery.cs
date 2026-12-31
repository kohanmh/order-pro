using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.Modules.Identity.Application.Users.Queries.GetUser;

namespace OrderPro.Modules.Identity.Application.Session.Queries.GetIdentitySession;

public sealed record IdentitySessionResponse(
    UserResponse CurrentUser,
    IReadOnlyList<string> Permissions,
    IReadOnlyDictionary<string, string> Settings,
    Guid? CustomerId = null,
    Guid? StoreId = null);

public sealed record GetIdentitySessionQuery(
    Guid UserId,
    IReadOnlyList<string> Permissions,
    string? ExternalSessionId = null)
    : IQuery<IdentitySessionResponse>;
