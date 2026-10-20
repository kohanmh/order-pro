using OrderPro.BuildingBlocks.Application.Messaging;

namespace OrderPro.Modules.Identity.Application.Users.Commands.ChangePassword;

public sealed record ChangePasswordCommand(
    Guid UserId,
    string? ClientId,
    string CurrentPassword,
    string NewPassword,
    string NewConfirmPassword) : ICommand;
