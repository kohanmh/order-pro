using System.Net.Http.Headers;
using Microsoft.AspNetCore.Http;

namespace OrderPro.Modules.Assistant.Infrastructure.Identity;

internal sealed class AuthTokenHandler(IHttpContextAccessor httpContextAccessor)
    : DelegatingHandler
{
    protected override async Task<HttpResponseMessage> SendAsync(
        HttpRequestMessage request,
        CancellationToken cancellationToken)
    {
        string? token = ExtractToken(httpContextAccessor.HttpContext);
        if (!string.IsNullOrWhiteSpace(token))
        {
            request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);
        }

        return await base.SendAsync(request, cancellationToken);
    }

    private static string? ExtractToken(HttpContext? context)
    {
        if (context is null)
        {
            return null;
        }

        string? authHeader = context.Request.Headers.Authorization.ToString();
        if (!string.IsNullOrWhiteSpace(authHeader)
            && authHeader.StartsWith("Bearer ", StringComparison.OrdinalIgnoreCase))
        {
            return authHeader["Bearer ".Length..];
        }

        return null;
    }
}
