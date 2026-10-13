using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.Identity.Application.Users.Commands.LoginUser;

namespace OrderPro.Modules.Identity.Application.Abstractions.Identity;

public interface IIdentityProviderService
{
    Task<Result<string>> RegisterUserAsync(UserModel user, CancellationToken cancellationToken = default);
    Task<Result<UserLoginResponse>> LoginUserAsync(string clientId, string username, string password, CancellationToken cancellationToken = default);
    Task<Result<UserLoginResponse>> RefreshTokenAsync(string clientId, string refreshToken, CancellationToken cancellationToken = default);
    Task<Result> LogoutUserAsync(
        string clientId,
        string refreshToken,
        string? accessToken,
        CancellationToken cancellationToken = default);
    Task<Result<UserLoginResponse>> IssueUserTokensAsync(string clientId, string identityId, CancellationToken cancellationToken = default);
}