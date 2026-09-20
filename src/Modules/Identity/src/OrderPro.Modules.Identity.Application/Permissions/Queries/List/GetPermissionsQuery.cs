using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.BuildingBlocks.Application.Pagination;

namespace OrderPro.Modules.Identity.Application.Permissions.Queries.List;

public sealed record GetPermissionsQuery(
    int Page,
    int PageSize,
    string? SearchTerm = null) : IQuery<PaginatedResult<PermissionItemResponse>>;


