namespace OrderPro.Modules.Identity.Application.Roles.Queries.GetRole;

public sealed record GetRoleQuery(int Id) : IQuery<RoleDetailResponse>;
