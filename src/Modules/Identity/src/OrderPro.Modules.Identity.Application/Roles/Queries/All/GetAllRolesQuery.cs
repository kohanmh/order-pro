namespace OrderPro.Modules.Identity.Application.Roles.Queries.All;

public sealed record GetAllRolesQuery(string SearchTerm = "") : IQuery<List<AllRoleItemResponse>>;