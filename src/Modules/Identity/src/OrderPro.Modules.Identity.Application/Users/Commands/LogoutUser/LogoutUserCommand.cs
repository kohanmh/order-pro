using OrderPro.BuildingBlocks.Application.Messaging;

namespace OrderPro.Modules.Identity.Application.Users.Commands.LogoutUser;

public sealed record LogoutUserCommand(
    string ClientId,
    string RefreshToken,
    string? AccessToken) : ICommand;
