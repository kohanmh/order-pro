using System.Globalization;
using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using System.Threading.RateLimiting;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Infrastructure;
using OrderPro.BuildingBlocks.Infrastructure.Authentication;

namespace OrderPro.Api.Configurations;

internal static class RateLimitingConfiguration
{
    public const string DefaultPolicyName = "default";

    public static IServiceCollection AddRateLimitingConfiguration(this IServiceCollection services)
    {
        services.AddRateLimiter(options =>
        {
            options.RejectionStatusCode = StatusCodes.Status429TooManyRequests;

            options.OnRejected = async (context, cancellationToken) =>
            {
                HttpContext httpContext = context.HttpContext;

                if (context.Lease.TryGetMetadata(MetadataName.RetryAfter, out TimeSpan retryAfter))
                {
                    httpContext.Response.Headers.RetryAfter = Math
                        .Ceiling(retryAfter.TotalSeconds)
                        .ToString(CultureInfo.InvariantCulture);
                }

                ProblemDetailsFactory problemDetailsFactory =
                    httpContext.RequestServices.GetRequiredService<ProblemDetailsFactory>();

                string detail = httpContext.Response.Headers.RetryAfter.Count > 0
                    ? $"Too many requests. Please try again after {httpContext.Response.Headers.RetryAfter} seconds."
                    : "Too many requests. Please try again later.";

                ProblemDetails problemDetails = problemDetailsFactory.CreateProblemDetails(
                    httpContext,
                    StatusCodes.Status429TooManyRequests,
                    title: "Too Many Requests",
                    detail: detail);

                await httpContext.Response.WriteAsJsonAsync(problemDetails, cancellationToken);
            };

            options.AddPolicy("customer-registration", httpContext =>
                RateLimitPartition.GetFixedWindowLimiter(
                    httpContext.Connection.RemoteIpAddress?.ToString() ?? "unknown",
                    static _ => new FixedWindowRateLimiterOptions
                    {
                        PermitLimit = 12,
                        Window = TimeSpan.FromMinutes(1)
                    }));

            options.AddPolicy(DefaultPolicyName, httpContext =>
            {
                // Prefer OrderPro user id from claims transformation after Keycloak JWT validation.
                string? userId = ResolveAuthenticatedUserId(httpContext.User);
                if (userId is null)
                {
                    // Unauthenticated auth endpoints are not host-throttled here.
                    // Identity OTP keeps its own domain limits. No shared guest bucket.
                    return RateLimitPartition.GetNoLimiter("unauthenticated");
                }

                // Cart mutations must not share the browse/read bucket: storefront listing
                // and search exhaust tokens quickly and were blocking add-to-basket with 429.
                if (IsCartMutationPath(httpContext.Request.Path))
                {
                    return RateLimitPartition.GetTokenBucketLimiter(
                        $"cart:{userId}",
                        static _ => new TokenBucketRateLimiterOptions
                        {
                            TokenLimit = 120,
                            QueueProcessingOrder = QueueProcessingOrder.OldestFirst,
                            QueueLimit = 0,
                            ReplenishmentPeriod = TimeSpan.FromMinutes(1),
                            TokensPerPeriod = 120,
                            AutoReplenishment = true
                        });
                }

                return RateLimitPartition.GetTokenBucketLimiter(
                    userId,
                    static _ => new TokenBucketRateLimiterOptions
                    {
                        TokenLimit = 600,
                        QueueProcessingOrder = QueueProcessingOrder.OldestFirst,
                        QueueLimit = 0,
                        ReplenishmentPeriod = TimeSpan.FromMinutes(1),
                        TokensPerPeriod = 300,
                        AutoReplenishment = true
                    });
            });
        });

        return services;
    }

    private static bool IsCartMutationPath(PathString path)
    {
        string value = path.Value ?? string.Empty;
        return value.Contains("/ordering/carts", StringComparison.OrdinalIgnoreCase);
    }

    private static string? ResolveAuthenticatedUserId(ClaimsPrincipal user)
    {
        string? value = user.FindFirst(CustomClaims.Sub)?.Value
            ?? user.FindFirst(JwtRegisteredClaimNames.Sub)?.Value
            ?? user.FindFirst(ClaimTypes.NameIdentifier)?.Value;

        return string.IsNullOrWhiteSpace(value) ? null : value.Trim();
    }
}
