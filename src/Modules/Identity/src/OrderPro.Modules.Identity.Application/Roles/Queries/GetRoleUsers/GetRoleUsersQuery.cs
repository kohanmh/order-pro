using OrderPro.BuildingBlocks.Application.Pagination;

namespace OrderPro.Modules.Identity.Application.Roles.Queries.GetRoleUsers;

public sealed record GetRoleUserQuery(
    int Id,
    int Page,
    int PageSize,
    string SearchTerm = "") : IQuery<PaginatedResult<RoleUserResponse>>;
