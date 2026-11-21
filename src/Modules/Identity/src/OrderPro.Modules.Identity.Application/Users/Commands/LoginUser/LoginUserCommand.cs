using OrderPro.BuildingBlocks.Application.Messaging;

namespace OrderPro.Modules.Identity.Application.Users.Commands.LoginUser;

public sealed record LoginUserCommand(
    string ClientId,
    string Username,
    string Password,
    string? IpAddress = null,
    string? UserAgent = null) : ICommand<UserLoginResponse>;
