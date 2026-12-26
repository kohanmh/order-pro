using OrderPro.BuildingBlocks.Application.Messaging;

namespace OrderPro.Modules.Identity.Application.Users.Queries.GetUserRoles;

public sealed record GetUserRolesQuery(Guid UserId, string SearchTerm = "") : IQuery<IReadOnlyList<UserRoleResponse>>;
