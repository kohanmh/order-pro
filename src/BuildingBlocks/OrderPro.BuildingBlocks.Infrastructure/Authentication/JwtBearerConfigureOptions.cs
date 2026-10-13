using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using OrderPro.BuildingBlocks.Application.Authentication;

namespace OrderPro.BuildingBlocks.Infrastructure.Authentication;

internal sealed class JwtBearerConfigureOptions(IConfiguration configuration)
    : IConfigureNamedOptions<JwtBearerOptions>
{
    private const string ConfigurationSectionName = "Authentication";

    public void Configure(JwtBearerOptions options)
    {
        configuration.GetSection(ConfigurationSectionName).Bind(options);

        options.Events = new JwtBearerEvents
        {
            OnAuthenticationFailed = context =>
            {
                Console.WriteLine("========== JWT AUTH FAILED ==========");
                Console.WriteLine(context.Exception.ToString());

                return Task.CompletedTask;
            },

            OnTokenValidated = async context =>
            {
                Console.WriteLine("========== JWT TOKEN VALIDATED ==========");

                foreach (Claim claim in context.Principal!.Claims)
                {
                    Console.WriteLine($"{claim.Type} = {claim.Value}");
                }

                IRevokedSessionStore store = context.HttpContext.RequestServices.GetRequiredService<IRevokedSessionStore>();
                CancellationToken cancellationToken = context.HttpContext.RequestAborted;
                string? sessionId = FirstClaim(context.Principal, "sid", JwtRegisteredClaimNames.Sid);
                string? tokenId = FirstClaim(context.Principal, JwtRegisteredClaimNames.Jti, "jti");

                if (!string.IsNullOrWhiteSpace(sessionId) && await store.IsSessionRevokedAsync(sessionId, cancellationToken))
                {
                    context.Fail("The session has been logged out.");
                    return;
                }

                if (!string.IsNullOrWhiteSpace(tokenId) && await store.IsTokenRevokedAsync(tokenId, cancellationToken))
                {
                    context.Fail("The access token has been logged out.");
                }
            },

            OnChallenge = context =>
            {
                Console.WriteLine("========== JWT CHALLENGE ==========");
                Console.WriteLine($"Error: {context.Error}");
                Console.WriteLine($"Description: {context.ErrorDescription}");

                return Task.CompletedTask;
            }
        };
    }

    private static string? FirstClaim(ClaimsPrincipal principal, params string[] types)
    {
        foreach (string type in types)
        {
            string? value = principal.FindFirst(type)?.Value;
            if (!string.IsNullOrWhiteSpace(value))
            {
                return value;
            }
        }

        return null;
    }

    public void Configure(string? name, JwtBearerOptions options)
    {
        Configure(options);
    }
}