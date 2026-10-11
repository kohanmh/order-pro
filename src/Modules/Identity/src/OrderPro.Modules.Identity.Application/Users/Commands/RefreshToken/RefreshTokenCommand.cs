using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.Modules.Identity.Application.Users.Commands.LoginUser;

namespace OrderPro.Modules.Identity.Application.Users.Commands.RefreshToken;

public sealed record RefreshTokenCommand(
    string ClientId,
    string RefreshToken) : ICommand<UserLoginResponse>;