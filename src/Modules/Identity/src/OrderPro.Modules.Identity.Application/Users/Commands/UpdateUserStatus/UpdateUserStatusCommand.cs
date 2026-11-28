using OrderPro.Modules.Identity.Domain.Users;
using OrderPro.Modules.Identity.Domain.Users.ValueObjects;
using OrderPro.BuildingBlocks.Application.Messaging;

namespace OrderPro.Modules.Identity.Application.Users.Commands.UpdateUserStatus;

public sealed record UpdateUserStatusCommand(
    Guid UserId,
    UserStatus Status) : ICommand;
