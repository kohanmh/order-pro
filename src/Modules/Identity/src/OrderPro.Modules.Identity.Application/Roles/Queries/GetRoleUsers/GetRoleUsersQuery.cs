using OrderPro.BuildingBlocks.Application.Messaging;

namespace OrderPro.Modules.Identity.Application.Roles.Queries.GetRoleUsers;

public sealed record GetRoleUserQuery(int Id) : IQuery<IReadOnlyList<RoleUserResponse>>;
