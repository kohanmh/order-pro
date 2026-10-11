using System.Net;
using System.Text.Json;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.Identity.Application.Abstractions.Identity;
using OrderPro.Modules.Identity.Application.Users.Commands.LoginUser;

namespace OrderPro.Modules.Identity.Infrastructure.Identity;

internal sealed class IdentityProviderService(
    KeyCloakClient keyCloakClient,
    IHttpClientFactory httpClientFactory,
    IOptions<KeyCloakOptions> options,
    ILogger<IdentityProviderService> logger)
    : IIdentityProviderService
{
    private const string PasswordCredentialType = "Password";
    private static readonly JsonSerializerOptions _jsonOptions = new() { PropertyNameCaseInsensitive = true };

    // POST /admin/realms/{realm}/users
    public async Task<Result<string>> RegisterUserAsync(UserModel user, CancellationToken cancellationToken = default)
    {
        var userRepresentation = new UserRepresentation(
            user.Email,
            user.Email,
            user.FirstName,
            user.LastName,
            true,
            true,
            [new CredentialRepresentation(PasswordCredentialType, user.Password, false)]);

        try
        {
            string identityId = await keyCloakClient.RegisterUserAsync(userRepresentation, cancellationToken);

            return identityId;
        }
        catch (HttpRequestException exception) when (exception.StatusCode == HttpStatusCode.Conflict)
        {
            logger.LogError(exception, "User registration failed");

            return Result.Failure<string>(IdentityProviderErrors.EmailIsNotUnique);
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

        string identityClientId = clientId == "admin" ? keyCloakOptions.PublicClientId : keyCloakOptions.CustomerClientId;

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
                tokenResponse.TokenType);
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

        string identityClientId = clientId == "admin" ? keyCloakOptions.PublicClientId : keyCloakOptions.CustomerClientId;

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
                tokenResponse.TokenType);
        }
        catch (HttpRequestException ex)
        {
            logger.LogError(ex, "Network error during Keycloak login");
            return Result.Failure<UserLoginResponse>(IdentityProviderErrors.IdentityProviderUnavailable);
        }
    }

}
