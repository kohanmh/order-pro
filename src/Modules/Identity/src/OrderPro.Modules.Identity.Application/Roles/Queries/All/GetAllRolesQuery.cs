namespace OrderPro.Modules.Identity.Application.Roles.Queries.All;

public sealed record GetAllRolesQuery() : IQuery<List<AllRoleItemResponse>>;