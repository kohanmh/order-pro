using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.Identity.Application.Users.Commands.LoginUser;

namespace OrderPro.Modules.Identity.Application.Abstractions.Identity;

public interface IIdentityProviderService
{
    Task<Result<string>> RegisterUserAsync(UserModel user, CancellationToken cancellationToken = default);
    Task<Result> EnableRegisteredCustomerAsync(Guid identityId, CancellationToken cancellationToken);
    Task<Result<UserLoginResponse>> LoginUserAsync(string clientId, string username, string password, CancellationToken cancellationToken = default);
    Task<Result<UserLoginResponse>> RefreshTokenAsync(string clientId, string refreshToken, CancellationToken cancellationToken = default);
    Task<Result> LogoutUserAsync(
        string clientId,
        string refreshToken,
        string? accessToken,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// Ends Keycloak sessions for the identity user.
    /// When <paramref name="externalSessionId"/> is set, only that session is removed;
    /// otherwise all sessions for the user are closed.
    /// </summary>
    Task<Result> RevokeExternalSessionAsync(
        string identityId,
        string? externalSessionId,
        CancellationToken cancellationToken = default);

    Task<Result> ChangePasswordAsync(string identityId, string newPassword, CancellationToken cancellationToken = default);
}
