using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.Modules.Identity.Domain.Roles;

namespace OrderPro.Modules.Identity.Application.Roles.Commands.CreateRole;

public sealed record CreateRoleCommand(
    string Name,
    ApplicationType Application,
    List<int> PermissionIds) : ICommand<int>;