namespace OrderPro.BuildingBlocks.Infrastructure.Authentication;

public static class CustomClaims
{
    public const string Sub = "sub";
    public const string Permission = "permission";

    /// <summary>
    /// OrderPro user security stamp. Bound into the Redis session at login and
    /// attached to <see cref="System.Security.Claims.ClaimsPrincipal"/> on each validated request
    /// (Keycloak does not mint this claim into the JWT wire token).
    /// </summary>
    public const string SecurityStamp = "security_stamp";
}
