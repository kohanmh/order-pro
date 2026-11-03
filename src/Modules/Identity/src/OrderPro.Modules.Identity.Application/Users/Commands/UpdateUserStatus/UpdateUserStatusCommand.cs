using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.Modules.Identity.Domain.Users;

namespace OrderPro.Modules.Identity.Application.Users.Commands.UpdateUserStatus;

public sealed record UpdateUserStatusCommand(
    Guid UserId,
    UserStatus Status) : ICommand;
