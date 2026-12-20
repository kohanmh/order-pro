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
            OnTokenValidated = async context =>
            {
                await AccessTokenValidator.ValidateToken(context);
            }
        };
    }

    public void Configure(string? name, JwtBearerOptions options) => Configure(options);
}
