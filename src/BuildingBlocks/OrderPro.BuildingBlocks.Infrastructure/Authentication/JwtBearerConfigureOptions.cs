using System.Security.Claims;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Options;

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

                await AccessTokenValidator.ValidateToken(context);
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

    public void Configure(string? name, JwtBearerOptions options) => Configure(options);
}
