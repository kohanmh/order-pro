using System.Security.Claims;
using System.Text.Json;
using OrderPro.BuildingBlocks.Infrastructure.Authentication;
using OrderPro.BuildingBlocks.Presentation.Results;
using MediatR;

namespace OrderPro.Modules.Assistant.Presentation;

internal static class AssistantHttp
{
    public static string Bearer(HttpContext httpContext)
    {
        string raw = httpContext.Request.Headers.Authorization.ToString();
        const string prefix = "Bearer ";
        return raw.StartsWith(prefix, StringComparison.OrdinalIgnoreCase)
            ? raw[prefix.Length..].Trim()
            : raw.Trim();
    }

    public static async Task<IResult> Checkout(
        Guid cartId,
        JsonElement body,
        HttpContext httpContext,
        ClaimsPrincipal claims,
        ISender sender,
        bool confirm,
        CancellationToken cancellationToken)
    {
        string bearer = Bearer(httpContext);
        if (string.IsNullOrWhiteSpace(bearer))
        {
            return Results.Unauthorized();
        }

        HashSet<string> permissions = claims.GetPermissions();
        if (!permissions.Contains(Permissions.CustomerAssistantWrite)
            || !permissions.Contains(Permissions.CustomerCheckoutWrite))
        {
            return Results.Forbid();
        }

        Result<string> result = await sender.Send(
            new CheckoutProxyCommand(cartId, claims.GetUserId(), bearer, body.GetRawText(), confirm),
            cancellationToken);
        return result.IsFailure
            ? ApiResults.Problem(Result.Failure(result.Error))
            : Results.Content(result.Value, "application/json");
    }
}
