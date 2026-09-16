namespace OrderPro.Api.Configurations;

internal static class CorsConfiguration
{
    public static IServiceCollection AddCorsConfiguration(
        this IServiceCollection services,
        IConfiguration configuration)
    {
        CorsOptions options = configuration.GetSection(CorsOptions.SectionName).Get<CorsOptions>()!;

        services.AddCors(cors =>
        {
            cors.AddPolicy("Default", policy =>
            {
                policy
                    .WithOrigins(options.AllowedOrigins)
                    .AllowAnyHeader()
                    .AllowAnyMethod()
                    .AllowCredentials();
            });
        });

        return services;
    }
}
