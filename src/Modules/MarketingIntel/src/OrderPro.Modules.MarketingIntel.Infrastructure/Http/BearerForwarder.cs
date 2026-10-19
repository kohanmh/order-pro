using System.Net.Http.Headers;
using Microsoft.AspNetCore.Http;

namespace OrderPro.Modules.MarketingIntel.Infrastructure.Http;

internal static class BearerForwarder
{
    public static void Apply(HttpRequestMessage request, IHttpContextAccessor httpContextAccessor)
    {
        string? bearer = httpContextAccessor.HttpContext?.Request.Headers.Authorization.ToString();
        if (string.IsNullOrWhiteSpace(bearer))
        {
            return;
        }

        if (bearer.StartsWith("Bearer ", StringComparison.OrdinalIgnoreCase))
        {
            request.Headers.Authorization = AuthenticationHeaderValue.Parse(bearer);
            return;
        }

        request.Headers.TryAddWithoutValidation("Authorization", bearer);
    }
}
