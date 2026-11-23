using OrderPro.BuildingBlocks.Application.Authorization;

namespace OrderPro.Modules.Identity.Application.Users.Queries.GetUserPermissions;

public sealed record GetUserPermissionsQuery(string IdentityId) : IQuery<PermissionsResponse>;
