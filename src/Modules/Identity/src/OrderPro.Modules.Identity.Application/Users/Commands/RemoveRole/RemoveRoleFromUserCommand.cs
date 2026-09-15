using OrderPro.BuildingBlocks.Application.Messaging;

namespace OrderPro.Modules.Identity.Application.Users.Commands.RemoveRole;

public sealed record RemoveRoleFromUserCommand(
    Guid UserId,
    int RoleId) : ICommand;