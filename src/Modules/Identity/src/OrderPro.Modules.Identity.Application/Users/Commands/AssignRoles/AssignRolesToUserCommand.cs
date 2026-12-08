namespace OrderPro.Modules.Identity.Application.Users.Commands.AssignRoles;

public sealed record AssignRolesToUserCommand(
    Guid UserId,
    List<int> RoleIds) : ICommand;