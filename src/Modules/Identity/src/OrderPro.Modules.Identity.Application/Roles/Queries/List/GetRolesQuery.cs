using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.BuildingBlocks.Application.Pagination;

namespace OrderPro.Modules.Identity.Application.Roles.Queries.List;

public sealed record GetRolesQuery(
    int Page,
    int PageSize,
    string? SearchTerm = null) : IQuery<PaginatedResult<RoleItemResponse>>;