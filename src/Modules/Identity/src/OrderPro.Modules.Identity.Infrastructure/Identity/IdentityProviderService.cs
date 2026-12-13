using System.Net;
using System.Text.Json;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Microsoft.IdentityModel.JsonWebTokens;
using OrderPro.BuildingBlocks.Application.Authentication;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.Identity.Application.Abstractions.Identity;
using OrderPro.Modules.Identity.Application.Users.Commands.LoginUser;

namespace OrderPro.Modules.Identity.Infrastructure.Identity;

internal sealed class IdentityProviderService(
    KeyCloakClient keyCloakClient,
    IHttpClientFactory httpClientFactory,
    IOptions<KeyCloakOptions> options,
    IRevokedSessionStore revokedSessions,
    ILogger<IdentityProviderService> logger)
    : IIdentityProviderService
{
    private const string PasswordCredentialType = "Password";
    private static readonly JsonSerializerOptions _jsonOptions = new() { PropertyNameCaseInsensitive = true };

    // POST /admin/realms/{realm}/users
    public async Task<Result<string>> RegisterUserAsync(UserModel user, CancellationToken cancellationToken = default)
    {
        var userRepresentation = new UserRepresentation(
            Id: user.UserId.ToString(),
            Username: user.RegistrationUsername ?? user.Mobile,
            user.Email,
            user.FirstName,
            user.LastName,
            user.EmailVerified,
            user.Enabled,
            [new CredentialRepresentation(PasswordCredentialType, user.Password, false)]);

        try
        {
            string identityId = await keyCloakClient.RegisterUserAsync(userRepresentation, cancellationToken);

            return identityId;
        }
        catch (HttpRequestException exception) when (exception.StatusCode == HttpStatusCode.Conflict)
        {
            if (!user.Enabled && user.RegistrationUsername is string registrationUsername)
            {
                return await RecoverCustomerRegistrationAsync(registrationUsername, user.Email, cancellationToken);
            }

            logger.LogError(exception, "User registration failed");

            return Result.Failure<string>(IdentityProviderErrors.EmailIsNotUnique);
        }
        catch (HttpRequestException)
        {
            return Result.Failure<string>(IdentityProviderErrors.IdentityProviderUnavailable);
        }
    }

    private async Task<Result<string>> RecoverCustomerRegistrationAsync(
        string username, string email, CancellationToken cancellationToken)
    {
        try
        {
            string? identityId = await keyCloakClient.FindDisabledRegistrationAsync(username, email, cancellationToken);
            return identityId is not null
                ? Result.Success(identityId)
                : Result.Failure<string>(IdentityProviderErrors.EmailIsNotUnique);
        }
        catch (HttpRequestException)
        {
            return Result.Failure<string>(IdentityProviderErrors.IdentityProviderUnavailable);
        }
        catch (JsonException)
        {
            return Result.Failure<string>(IdentityProviderErrors.IdentityProviderUnavailable);
        }
    }

    public async Task<Result> EnableRegisteredCustomerAsync(Guid identityId, CancellationToken cancellationToken)
    {
        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        timeout.CancelAfter(TimeSpan.FromSeconds(10));

        try
        {
            await keyCloakClient.EnableUserAsync(identityId, timeout.Token);
            return Result.Success();
        }
        catch (HttpRequestException)
        {
            return Result.Failure(IdentityProviderErrors.IdentityProviderUnavailable);
        }
        catch (OperationCanceledException) when (!cancellationToken.IsCancellationRequested)
        {
            return Result.Failure(IdentityProviderErrors.IdentityProviderUnavailable);
        }
    }

    // POST /realms/orderpro/protocol/openid-connect/token
    public async Task<Result<UserLoginResponse>> LoginUserAsync(
        string clientId,
        string username,
        string password,
        CancellationToken cancellationToken = default)
    {
        KeyCloakOptions keyCloakOptions = options.Value;

        HttpClient httpClient = httpClientFactory.CreateClient("KeycloakPublicClient");

        string identityClientId = ResolvePublicClientId(clientId, keyCloakOptions);

        var formData = new Dictionary<string, string>
        {
            ["grant_type"] = "password",
            ["client_id"] = identityClientId,
            ["scope"] = "openid email",
            ["username"] = username,
            ["password"] = password
        };
        using var requestContent = new FormUrlEncodedContent(formData);

        try
        {
            HttpResponseMessage response = await httpClient.PostAsync("protocol/openid-connect/token", requestContent, cancellationToken);

            if (!response.IsSuccessStatusCode)
            {
                if (response.StatusCode == HttpStatusCode.Unauthorized || response.StatusCode == HttpStatusCode.BadRequest)
                {
                    logger.LogWarning("Invalid credentials for user: {Username}", username);
                    return Result.Failure<UserLoginResponse>(IdentityProviderErrors.InvalidCredentials);
                }

                logger.LogError("Keycloak login failed with status {StatusCode}", response.StatusCode);
                return Result.Failure<UserLoginResponse>(IdentityProviderErrors.IdentityProviderUnavailable);
            }

            string jsonResponse = await response.Content.ReadAsStringAsync(cancellationToken);

            KeycloakTokenResponse tokenResponse = JsonSerializer.Deserialize<KeycloakTokenResponse>(jsonResponse, _jsonOptions);

            if (tokenResponse == null)
            {
                return Result.Failure<UserLoginResponse>(IdentityProviderErrors.InvalidTokenResponse);
            }

            return new UserLoginResponse(
                tokenResponse.AccessToken,
                tokenResponse.RefreshToken,
                tokenResponse.ExpiresIn,
                tokenResponse.TokenType,
                tokenResponse.RefreshExpiresIn);
        }
        catch (HttpRequestException ex)
        {
            logger.LogError(ex, "Network error during Keycloak login");
            return Result.Failure<UserLoginResponse>(IdentityProviderErrors.IdentityProviderUnavailable);
        }
    }

    public async Task<Result<UserLoginResponse>> RefreshTokenAsync(string clientId, string refreshToken, CancellationToken cancellationToken = default)
    {
        KeyCloakOptions keyCloakOptions = options.Value;

        string identityClientId = ResolvePublicClientId(clientId, keyCloakOptions);

        HttpClient httpClient = httpClientFactory.CreateClient("KeycloakPublicClient");

        var formData = new Dictionary<string, string>
        {
            ["grant_type"] = "refresh_token",
            ["client_id"] = identityClientId,
            ["refresh_token"] = refreshToken
        };

        using var requestContent = new FormUrlEncodedContent(formData);

        try
        {
            HttpResponseMessage response = await httpClient.PostAsync("protocol/openid-connect/token", requestContent, cancellationToken);

            if (!response.IsSuccessStatusCode)
            {
                if (response.StatusCode == HttpStatusCode.Unauthorized || response.StatusCode == HttpStatusCode.BadRequest)
                {
                    logger.LogWarning("Your refresh token expired.");
                    return Result.Failure<UserLoginResponse>(IdentityProviderErrors.RefreshTokenExpired);
                }

                logger.LogError("Keycloak refresh token failed with status {StatusCode}", response.StatusCode);
                return Result.Failure<UserLoginResponse>(IdentityProviderErrors.IdentityProviderUnavailable);
            }

            string jsonResponse = await response.Content.ReadAsStringAsync(cancellationToken);

            KeycloakTokenResponse tokenResponse = JsonSerializer.Deserialize<KeycloakTokenResponse>(jsonResponse, _jsonOptions);

            if (tokenResponse == null)
            {
                return Result.Failure<UserLoginResponse>(IdentityProviderErrors.InvalidTokenResponse);
            }

            return new UserLoginResponse(
                tokenResponse.AccessToken,
                tokenResponse.RefreshToken,
                tokenResponse.ExpiresIn,
                tokenResponse.TokenType,
                tokenResponse.RefreshExpiresIn);
        }
        catch (HttpRequestException ex)
        {
            logger.LogError(ex, "Network error during Keycloak login");
            return Result.Failure<UserLoginResponse>(IdentityProviderErrors.IdentityProviderUnavailable);
        }
    }

    public async Task<Result> LogoutUserAsync(
        string clientId,
        string refreshToken,
        string? accessToken,
        CancellationToken cancellationToken = default)
    {
        KeyCloakOptions keyCloakOptions = options.Value;
        string identityClientId = ResolvePublicClientId(clientId, keyCloakOptions);
        HttpClient httpClient = httpClientFactory.CreateClient("KeycloakPublicClient");

        var formData = new Dictionary<string, string>
        {
            ["client_id"] = identityClientId,
            ["refresh_token"] = refreshToken
        };

        using var requestContent = new FormUrlEncodedContent(formData);

        try
        {
            HttpResponseMessage response = await httpClient.PostAsync(
                "protocol/openid-connect/logout",
                requestContent,
                cancellationToken);

            if (response.IsSuccessStatusCode)
            {
                await RevokeLocalSessionAsync(refreshToken, accessToken, cancellationToken);
                return Result.Success();
            }

            if (response.StatusCode is HttpStatusCode.Unauthorized or HttpStatusCode.BadRequest)
            {
                logger.LogWarning(
                    "Keycloak logout rejected for client {ClientId} with status {StatusCode}",
                    identityClientId,
                    response.StatusCode);
                return Result.Failure(IdentityProviderErrors.LogoutFailed);
            }

            logger.LogError("Keycloak logout failed with status {StatusCode}", response.StatusCode);
            return Result.Failure(IdentityProviderErrors.IdentityProviderUnavailable);
        }
        catch (HttpRequestException ex)
        {
            logger.LogError(ex, "Network error during Keycloak logout");
            return Result.Failure(IdentityProviderErrors.IdentityProviderUnavailable);
        }
    }

    public async Task<Result> RevokeExternalSessionAsync(
        string identityId,
        string? externalSessionId,
        CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(identityId))
        {
            return Result.Failure(IdentityProviderErrors.LogoutFailed);
        }

        try
        {
            if (!string.IsNullOrWhiteSpace(externalSessionId))
            {
                await keyCloakClient.DeleteSessionAsync(externalSessionId.Trim(), cancellationToken);
            }
            else
            {
                await keyCloakClient.LogoutUserSessionsAsync(identityId.Trim(), cancellationToken);
            }

            return Result.Success();
        }
        catch (HttpRequestException ex)
        {
            logger.LogError(
                ex,
                "Keycloak session revoke failed for identity {IdentityId} session {ExternalSessionId}",
                identityId,
                externalSessionId);
            return Result.Failure(IdentityProviderErrors.IdentityProviderUnavailable);
        }
    }

    private async Task<Result<UserLoginResponse>> PostTokenAsync(
        HttpClient httpClient,
        Dictionary<string, string> formData,
        string operation,
        CancellationToken cancellationToken)
    {
        Result<KeycloakTokenResponse> token = await PostTokenResponseAsync(
            httpClient,
            formData,
            requireRefreshToken: true,
            operation,
            cancellationToken);
        return token.IsFailure
            ? Result.Failure<UserLoginResponse>(token.Error)
            : new UserLoginResponse(
                token.Value.AccessToken,
                token.Value.RefreshToken,
                token.Value.ExpiresIn,
                token.Value.TokenType,
                token.Value.RefreshExpiresIn);
    }

    private async Task<Result<KeycloakTokenResponse>> PostTokenResponseAsync(
        HttpClient httpClient,
        Dictionary<string, string> formData,
        bool requireRefreshToken,
        string operation,
        CancellationToken cancellationToken)
    {
        using var requestContent = new FormUrlEncodedContent(formData);
        try
        {
            HttpResponseMessage response = await httpClient.PostAsync(
                "protocol/openid-connect/token",
                requestContent,
                cancellationToken);
            if (!response.IsSuccessStatusCode)
            {
                logger.LogWarning(
                    "Keycloak {Operation} failed with status {StatusCode}",
                    operation,
                    response.StatusCode);
                return Result.Failure<KeycloakTokenResponse>(
                    response.StatusCode is HttpStatusCode.Unauthorized or HttpStatusCode.BadRequest or HttpStatusCode.Forbidden
                        ? IdentityProviderErrors.UserTokenIssueFailed
                        : IdentityProviderErrors.IdentityProviderUnavailable);
            }

            string jsonResponse = await response.Content.ReadAsStringAsync(cancellationToken);
            KeycloakTokenResponse? tokenResponse = JsonSerializer.Deserialize<KeycloakTokenResponse>(jsonResponse, _jsonOptions);
            if (tokenResponse is null
                || string.IsNullOrWhiteSpace(tokenResponse.AccessToken)
                || requireRefreshToken && string.IsNullOrWhiteSpace(tokenResponse.RefreshToken))
            {
                return Result.Failure<KeycloakTokenResponse>(IdentityProviderErrors.InvalidTokenResponse);
            }

            return tokenResponse;
        }
        catch (HttpRequestException ex)
        {
            logger.LogError(ex, "Network error during Keycloak {Operation}", operation);
            return Result.Failure<KeycloakTokenResponse>(IdentityProviderErrors.IdentityProviderUnavailable);
        }
    }

    private async Task RevokeLocalSessionAsync(
        string refreshToken,
        string? accessToken,
        CancellationToken cancellationToken)
    {
        var sessionIds = new HashSet<string>(StringComparer.Ordinal);
        var tokenIds = new HashSet<string>(StringComparer.Ordinal);
        var ttl = TimeSpan.FromHours(1);

        foreach (string? token in new[] { refreshToken, accessToken })
        {
            if (!TryReadJwt(token, out string? sessionId, out string? tokenId, out TimeSpan tokenTtl))
            {
                continue;
            }

            if (!string.IsNullOrWhiteSpace(sessionId))
            {
                sessionIds.Add(sessionId);
            }

            if (!string.IsNullOrWhiteSpace(tokenId))
            {
                tokenIds.Add(tokenId);
            }

            if (tokenTtl > ttl)
            {
                ttl = tokenTtl;
            }
        }

        foreach (string sessionId in sessionIds)
        {
            await revokedSessions.RevokeSessionAsync(sessionId, ttl, cancellationToken);
        }

        foreach (string tokenId in tokenIds)
        {
            await revokedSessions.RevokeTokenAsync(tokenId, ttl, cancellationToken);
        }

        if (sessionIds.Count == 0 && tokenIds.Count == 0)
        {
            logger.LogWarning("Logout succeeded in Keycloak but no sid/jti was found to revoke locally.");
        }
    }

    public async Task<Result> ChangePasswordAsync(
        string identityId,
        string newPassword,
        CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(identityId) || string.IsNullOrWhiteSpace(newPassword))
        {
            return Result.Failure(IdentityProviderErrors.PasswordChangeFailed);
        }

        try
        {
            await keyCloakClient.ResetPasswordAsync(
                identityId,
                new CredentialRepresentation(PasswordCredentialType, newPassword, false),
                cancellationToken);
            return Result.Success();
        }
        catch (HttpRequestException exception) when (exception.StatusCode is HttpStatusCode.BadRequest)
        {
            logger.LogWarning(exception, "Keycloak rejected the new password for identity {IdentityId}", identityId);
            return Result.Failure(IdentityProviderErrors.PasswordChangeFailed);
        }
        catch (HttpRequestException exception) when (exception.StatusCode is HttpStatusCode.NotFound)
        {
            logger.LogWarning(exception, "Keycloak user not found for identity {IdentityId}", identityId);
            return Result.Failure(IdentityProviderErrors.PasswordChangeFailed);
        }
        catch (HttpRequestException exception)
        {
            logger.LogError(exception, "Keycloak password change failed for identity {IdentityId}", identityId);
            return Result.Failure(IdentityProviderErrors.IdentityProviderUnavailable);
        }
    }

    private static bool TryReadJwt(string? token, out string? sessionId, out string? tokenId, out TimeSpan ttl)
    {
        sessionId = null;
        tokenId = null;
        ttl = TimeSpan.FromHours(1);
        if (string.IsNullOrWhiteSpace(token) || token.Count(c => c == '.') != 2)
        {
            return false;
        }

        try
        {
            var jwt = new JsonWebToken(token);
            sessionId = jwt.TryGetPayloadValue("sid", out string? sid) ? sid : null;
            if (string.IsNullOrWhiteSpace(sessionId) && jwt.TryGetPayloadValue("session_state", out string? sessionState))
            {
                sessionId = sessionState;
            }

            tokenId = jwt.Id;
            if (jwt.ValidTo != DateTime.MinValue && jwt.ValidTo > DateTime.UtcNow)
            {
                ttl = jwt.ValidTo.ToUniversalTime() - DateTime.UtcNow;
            }

            return !string.IsNullOrWhiteSpace(sessionId) || !string.IsNullOrWhiteSpace(tokenId);
        }
        catch (Exception)
        {
            return false;
        }
    }

    private static string ResolvePublicClientId(string clientId, KeyCloakOptions keyCloakOptions) =>
        clientId switch
        {
            "admin" => keyCloakOptions.PublicClientId,
            "customer" => keyCloakOptions.CustomerClientId,
            "sales" => keyCloakOptions.SalesClientId,
            "driver" => keyCloakOptions.DriverClientId,
            _ => throw new ArgumentOutOfRangeException(nameof(clientId), clientId, "Unsupported public client.")
        };

}
