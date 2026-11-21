using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.Extensions.DependencyInjection;
using OrderPro.BuildingBlocks.Application.Authentication;

namespace OrderPro.BuildingBlocks.Infrastructure.Authentication;

/// <summary>
/// Post-signature access-token checks: logout deny-list + OrderPro Redis session gate.
/// </summary>
internal static class AccessTokenValidator
{
    public static async Task ValidateToken(TokenValidatedContext context)
    {
        ClaimsPrincipal principal = context.Principal
            ?? throw new InvalidOperationException("Validated token has no principal.");

        CancellationToken cancellationToken = context.HttpContext.RequestAborted;
        IServiceProvider services = context.HttpContext.RequestServices;

        string? sessionId = FirstClaim(principal, "sid", JwtRegisteredClaimNames.Sid, "session_state");
        string? tokenId = FirstClaim(principal, JwtRegisteredClaimNames.Jti, "jti");

        IRevokedSessionStore revoked = services.GetRequiredService<IRevokedSessionStore>();

        if (!string.IsNullOrWhiteSpace(sessionId)
            && await revoked.IsSessionRevokedAsync(sessionId, cancellationToken))
        {
            context.Fail("The session has been logged out.");
            return;
        }

        if (!string.IsNullOrWhiteSpace(tokenId)
            && await revoked.IsTokenRevokedAsync(tokenId, cancellationToken))
        {
            context.Fail("The access token has been logged out.");
            return;
        }

        ITokenSessionGate? sessionGate = services.GetService<ITokenSessionGate>();
        if (sessionGate is null)
        {
            return;
        }

        TokenSessionEvaluation evaluation = await sessionGate.EvaluateAsync(sessionId, cancellationToken);
        if (!evaluation.IsAllowed)
        {
            context.Fail(evaluation.FailureReason ?? "The session is no longer active.");
            return;
        }

        if (evaluation.SecurityStamp is Guid stamp)
        {
            AttachSecurityStampClaim(principal, stamp);
        }
    }

    private static void AttachSecurityStampClaim(ClaimsPrincipal principal, Guid securityStamp)
    {
        if (principal.Identity is not ClaimsIdentity identity)
        {
            return;
        }

        Claim? existing = identity.FindFirst(CustomClaims.SecurityStamp);
        if (existing is not null)
        {
            identity.RemoveClaim(existing);
        }

        identity.AddClaim(new Claim(CustomClaims.SecurityStamp, securityStamp.ToString("D")));
    }

    private static string? FirstClaim(ClaimsPrincipal principal, params string[] types)
    {
        foreach (string type in types)
        {
            string? value = principal.FindFirst(type)?.Value;
            if (!string.IsNullOrWhiteSpace(value))
            {
                return value.Trim();
            }
        }

        return null;
    }
}
