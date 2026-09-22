using OrderPro.BuildingBlocks.Application.Messaging;

namespace OrderPro.Modules.Identity.Application.Users.Commands.LoginUser;

public sealed record LoginUserCommand(
    string ClientId,
    string Username,
    string Password) : ICommand<UserLoginResponse>;