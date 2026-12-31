using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Http;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.Notification.Application.Abstractions.Security;
using System.Security.Claims;

namespace OrderPro.Modules.Notification.Infrastructure.Security;

internal sealed class NotificationCaller(
    IHttpContextAccessor accessor, IAuthorizationPolicyProvider policies, IAuthorizationService authorization) : INotificationCaller
{
    private static readonly Error Unauthorized = Error.Unauthorized("Notification.IdentityRequired", "Authenticated user is required.");
    private static readonly Error Forbidden = Error.Forbidden("Notification.PermissionRequired", "Notification access was denied.");

    public async Task<Result<ClaimsPrincipal>> AuthorizeAsync(string? policy, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        HttpContext? context = accessor.HttpContext;
        if (context is null || !context.Request.Headers.Authorization.ToString().StartsWith("Bearer ", StringComparison.OrdinalIgnoreCase))
        {
            return Result.Failure<ClaimsPrincipal>(Unauthorized);
        }

        AuthenticateResult authentication = await context.AuthenticateAsync(JwtBearerDefaults.AuthenticationScheme);
        if (!authentication.Succeeded || authentication.Principal is not { } principal
            || !principal.Identities.Any(identity => identity.IsAuthenticated))
        {
            return Result.Failure<ClaimsPrincipal>(Unauthorized);
        }

        AuthorizationPolicy? required = policy is null ? await policies.GetDefaultPolicyAsync() : await policies.GetPolicyAsync(policy);
        bool allowed = required is not null && (await authorization.AuthorizeAsync(principal, context, required)).Succeeded;
        cancellationToken.ThrowIfCancellationRequested();
        return allowed ? Result.Success(principal) : Result.Failure<ClaimsPrincipal>(Forbidden);
    }
}
