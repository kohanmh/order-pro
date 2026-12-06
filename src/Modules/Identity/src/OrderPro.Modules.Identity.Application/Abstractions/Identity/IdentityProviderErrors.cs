using OrderPro.BuildingBlocks.Domain;

namespace OrderPro.Modules.Identity.Application.Abstractions.Identity;

public static class IdentityProviderErrors
{
    public static readonly Error EmailIsNotUnique = Error.Conflict(
        "Identity.EmailIsNotUnique",
        "The specified email is not unique.");

    public static readonly Error InvalidCredentials = Error.Problem(
        "Identity.InvalidCredentials",
        "Invalid username or password.");

    public static readonly Error IdentityProviderUnavailable = Error.Failure(
        "Identity.IdentityProviderUnavailable",
        "The identity provider service is currently unavailable. Please try again later.");

    public static readonly Error InvalidTokenResponse = Error.Failure(
        "Identity.InvalidTokenResponse",
        "The identity provider returned an invalid or empty token response.");

    public static readonly Error RefreshTokenExpired = Error.Unauthorized(
        "Identity.ExpiredRefreshToken",
        "Your refresh token expired.");

    public static readonly Error LogoutFailed = Error.Unauthorized(
        "Identity.LogoutFailed",
        "The session could not be closed for this client.");

    public static readonly Error UserTokenIssueFailed = Error.Failure(
        "Identity.UserTokenIssueFailed",
        "The identity provider could not issue tokens for the verified user.");

    public static readonly Error PasswordChangeFailed = Error.Problem(
        "Identity.PasswordChangeFailed",
        "The identity provider rejected the new password.");
    
    public static readonly Error UserNotFound = Error.Problem(
        "Identity.UserNotFound",
        "The user not found.");
}

