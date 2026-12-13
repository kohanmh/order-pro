using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace OrderPro.Modules.Identity.Infrastructure.Identity;

internal sealed class KeyCloakClient(HttpClient httpClient)
{
    private static readonly JsonSerializerOptions _jsonSerializerOptions = new()
    {
        PropertyNameCaseInsensitive = true
    };
    internal async Task<string> RegisterUserAsync(UserRepresentation user, CancellationToken cancellationToken = default)
    {
        using HttpResponseMessage response = await httpClient.PostAsJsonAsync("users", user, cancellationToken);
        response.EnsureSuccessStatusCode();
        return ExtractIdentityIdFromLocationHeader(response);
    }

    internal async Task<string?> FindDisabledRegistrationAsync(
        string username, string email, CancellationToken cancellationToken)
    {
        string path = $"users?username={Uri.EscapeDataString(username)}&exact=true&max=2";
        KeycloakRegistration[]? users = await httpClient.GetFromJsonAsync<KeycloakRegistration[]>(
            path, cancellationToken);
        return users is [{ Enabled: false } user]
            && string.Equals(user.Username, username, StringComparison.Ordinal)
            && string.Equals(user.Email, email, StringComparison.OrdinalIgnoreCase)
            ? user.Id
            : null;
    }

    private sealed record KeycloakRegistration(string? Id, string? Username, string? Email, bool? Enabled);

    internal async Task EnableUserAsync(Guid id, CancellationToken cancellationToken)
    {
        using HttpResponseMessage response = await httpClient.PutAsJsonAsync(
            $"users/{id:D}", new { enabled = true }, cancellationToken);
        response.EnsureSuccessStatusCode();
    }

    internal async Task<KeycloakTokenResponse> LoginUserAsync(
        string username,
        string password,
        string clientId,
        CancellationToken cancellationToken = default)
    {
        using var requestContent = new FormUrlEncodedContent(
        [
            new KeyValuePair<string, string>("grant_type", "password"),
            new KeyValuePair<string, string>("client_id", clientId),
            new KeyValuePair<string, string>("scope", "openid email"),
            new KeyValuePair<string, string>("username", username),
            new KeyValuePair<string, string>("password", password)
        ]);

        HttpResponseMessage? response = await httpClient.PostAsync("protocol/openid-connect/token", requestContent, cancellationToken);

        if (!response.IsSuccessStatusCode)
        {
            string errorContent = await response.Content.ReadAsStringAsync(cancellationToken);

            throw new KeycloakLoginException($"Keycloak login failed. Status: {response.StatusCode}. Details: {errorContent}");
        }

        string jsonResponse = await response.Content.ReadAsStringAsync(cancellationToken);

        KeycloakTokenResponse? tokenResponse = JsonSerializer.Deserialize<KeycloakTokenResponse>(jsonResponse, _jsonSerializerOptions)
                    ?? throw new InvalidOperationException("Failed to deserialize Keycloak token response.");

        return tokenResponse;
    }
    private static string ExtractIdentityIdFromLocationHeader(
        HttpResponseMessage httpResponseMessage)
    {
        const string usersSegmentName = "users/";

        string? locationHeader = httpResponseMessage.Headers.Location?.PathAndQuery;

        if (locationHeader is null)
        {
            throw new InvalidOperationException("Location header is null");
        }

        int userSegmentValueIndex = locationHeader.IndexOf(
            usersSegmentName,
            StringComparison.InvariantCultureIgnoreCase);

        string identityId = locationHeader.Substring(userSegmentValueIndex + usersSegmentName.Length);

        return identityId;
    }

    internal async Task ResetPasswordAsync(
        string identityId,
        CredentialRepresentation credential,
        CancellationToken cancellationToken = default)
    {
        HttpResponseMessage response = await httpClient.PutAsJsonAsync(
            $"users/{identityId}/reset-password",
            credential,
            cancellationToken);
        response.EnsureSuccessStatusCode();
    }

    /// <summary>DELETE /admin/realms/{realm}/sessions/{sessionId}</summary>
    internal async Task DeleteSessionAsync(string sessionId, CancellationToken cancellationToken = default)
    {
        HttpResponseMessage response = await httpClient.DeleteAsync(
            $"sessions/{Uri.EscapeDataString(sessionId)}",
            cancellationToken);
        if (response.StatusCode == System.Net.HttpStatusCode.NotFound)
        {
            return;
        }

        response.EnsureSuccessStatusCode();
    }

    /// <summary>POST /admin/realms/{realm}/users/{id}/logout</summary>
    internal async Task LogoutUserSessionsAsync(string identityId, CancellationToken cancellationToken = default)
    {
        HttpResponseMessage response = await httpClient.PostAsync(
            $"users/{Uri.EscapeDataString(identityId)}/logout",
            content: null,
            cancellationToken);
        if (response.StatusCode == System.Net.HttpStatusCode.NotFound)
        {
            return;
        }

        response.EnsureSuccessStatusCode();
    }

}
internal sealed record KeycloakTokenResponse(
        [property: JsonPropertyName("access_token")] string AccessToken,
        [property: JsonPropertyName("refresh_token")] string RefreshToken,
        [property: JsonPropertyName("expires_in")] int ExpiresIn,
        [property: JsonPropertyName("token_type")] string TokenType,
        [property: JsonPropertyName("refresh_expires_in")] int? RefreshExpiresIn = null);

public sealed class KeycloakLoginException : Exception
{
    public KeycloakLoginException(string message) : base(message) { }
}
