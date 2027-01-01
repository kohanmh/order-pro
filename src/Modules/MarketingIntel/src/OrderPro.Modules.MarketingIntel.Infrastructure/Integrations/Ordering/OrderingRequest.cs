using Microsoft.AspNetCore.Http;

namespace OrderPro.Modules.MarketingIntel.Infrastructure.Http;

internal static class OrderingRequest
{
    internal static bool HasBearerCaller(IHttpContextAccessor http) =>
        http.HttpContext is { User.Identity.IsAuthenticated: true } context
        && context.Request.Headers.Authorization.ToString().StartsWith("Bearer ", StringComparison.OrdinalIgnoreCase);
}
