using OrderPro.BuildingBlocks.Application.Messaging;

namespace OrderPro.Modules.Identity.Application.Permissions.Queries.All;

public sealed record GetPermissionsGroupedQuery(string SearchTerm = "")
    : IQuery<List<PermissionModuleResponse>>;


