using System.Security.Claims;
using OrderPro.Modules.Catalog.PublicApi;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Http;
using OrderPro.BuildingBlocks.Application.Authentication;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.Catalog.Application.Abstractions.Identity;

namespace OrderPro.Modules.Catalog.Infrastructure.Identity;

internal sealed class CatalogStorefrontCaller(
    IHttpContextAccessor accessor, IAuthorizationService authorization, IAuthorizationPolicyProvider policies) : ICatalogStorefrontCaller
{
    public async Task<Result<ClaimsPrincipal>> AuthorizeAsync(Guid userId, bool requireCatalogRead, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        if (accessor.HttpContext is not { User.Identity.IsAuthenticated: true } context
            || !CatalogCallerIdentity.TryGetId(context.User, out Guid subject) || subject != userId
            || !context.Request.Headers.Authorization.ToString().StartsWith("Bearer ", StringComparison.OrdinalIgnoreCase))
        {
            return Result.Failure<ClaimsPrincipal>(Error.Unauthorized("Catalog.CallerUnauthorized", "The authenticated caller does not match the request."));
        }

        AuthorizationResult result = requireCatalogRead
            ? await authorization.AuthorizeAsync(context.User, context, CatalogStorefrontPermissions.Read)
            : await authorization.AuthorizeAsync(context.User, context, (await policies.GetDefaultPolicyAsync()).Requirements);
        return result.Succeeded ? Result.Success(context.User)
            : Result.Failure<ClaimsPrincipal>(Error.Forbidden("Catalog.CallerForbidden", "Catalog access is denied."));
    }
}
