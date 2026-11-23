namespace OrderPro.Modules.Identity.Application.Roles.Commands.UpdateRole;

public sealed record UpdateRoleCommand(
    int Id,
    string Name,
    List<int> PermissionIds) : ICommand;
