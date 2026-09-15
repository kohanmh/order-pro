using OrderPro.BuildingBlocks.Application.Messaging;

namespace OrderPro.Modules.Identity.Application.Roles.Commands.CreateRole;

public sealed record CreateRoleCommand(
    string Name,
    List<int> PermissionIds) : ICommand<int>;