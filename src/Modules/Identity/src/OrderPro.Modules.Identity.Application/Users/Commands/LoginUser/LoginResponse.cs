namespace OrderPro.Modules.Identity.Application.Users.Commands.LoginUser;

public sealed record UserLoginResponse(
    string AccessToken,
    string RefreshToken,
    int ExpiresIn,
    string TokenType,
    int? RefreshExpiresIn = null);