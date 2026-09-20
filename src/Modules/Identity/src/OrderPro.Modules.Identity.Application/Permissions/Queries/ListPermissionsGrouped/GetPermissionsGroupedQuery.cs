using OrderPro.BuildingBlocks.Application.Messaging;

namespace OrderPro.Modules.Identity.Application.Permissions.Queries.ListPermissionsGrouped;

public sealed record GetPermissionsGroupedQuery
    : IQuery<List<PermissionModuleResponse>>;


