using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using OrderPro.BuildingBlocks.Application.Exceptions;

namespace OrderPro.BuildingBlocks.Infrastructure.Authentication;

public static class ClaimsPrincipalExtensions
{
    public static Guid GetUserId(this ClaimsPrincipal? principal)
    {
        string? userId = principal?.FindFirst(CustomClaims.Sub)?.Value;

        return Guid.TryParse(userId, out Guid parsedUserId) ?
            parsedUserId :
            throw new OrderProException("User identifier is unavailable");
    }

    /// <summary>Keycloak session id (<c>sid</c>) used to resolve the SQL <c>Sessions</c> row.</summary>
    public static string? GetExternalSessionId(this ClaimsPrincipal? principal)
    {
        string? sid = principal?.FindFirst("sid")?.Value
            ?? principal?.FindFirst(JwtRegisteredClaimNames.Sid)?.Value
            ?? principal?.FindFirst("session_state")?.Value;
        return string.IsNullOrWhiteSpace(sid) ? null : sid.Trim();
    }

    public static string GetIdentityId(this ClaimsPrincipal? principal)
    {
        return principal?.FindFirst(ClaimTypes.NameIdentifier)?.Value ??
               throw new OrderProException("User identity is unavailable");
    }

    /// <summary>
    /// OrderPro <c>security_stamp</c> attached after <see cref="AccessTokenValidator.ValidateToken"/>.
    /// </summary>
    public static Guid? GetSecurityStamp(this ClaimsPrincipal? principal)
    {
        string? value = principal?.FindFirst(CustomClaims.SecurityStamp)?.Value;
        return Guid.TryParse(value, out Guid stamp) ? stamp : null;
    }

    public static HashSet<string> GetPermissions(this ClaimsPrincipal? principal)
    {
        IEnumerable<Claim> permissionClaims = principal?.FindAll(CustomClaims.Permission) ??
                                              throw new OrderProException("Permissions are unavailable");

        return permissionClaims.Select(c => c.Value).ToHashSet();
    }
}
