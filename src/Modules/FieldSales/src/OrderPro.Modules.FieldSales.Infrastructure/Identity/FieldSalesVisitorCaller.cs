using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Http;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.FieldSales.Application.Abstractions.Identity;

namespace OrderPro.Modules.FieldSales.Infrastructure.Identity;

internal sealed class FieldSalesVisitorCaller(IHttpContextAccessor accessor, IAuthorizationService authorization) : IFieldSalesVisitorCaller
{
    public async Task<Result<string>> AuthorizeAsync(Guid subjectId, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        if (accessor.HttpContext is not { User.Identity.IsAuthenticated: true } context
            || !Guid.TryParse(context.User.FindFirst(ClaimTypes.NameIdentifier)?.Value ?? context.User.FindFirst("sub")?.Value, out Guid actor)
            || actor == Guid.Empty || actor != subjectId)
        {
            return Result.Failure<string>(Error.Unauthorized("FieldSales.CallerUnauthorized", "The authenticated caller does not match the request."));
        }

        AuthorizationResult result = await authorization.AuthorizeAsync(context.User, context, "visitor-app:access");
        if (!result.Succeeded)
        {
            return Result.Failure<string>(Error.Forbidden("FieldSales.CallerForbidden", "Visitor access is denied."));
        }

        // Local context only; the directory adapter uses the nonempty token as a legacy caller-presence gate.
        // No network call or bearer forwarding occurs.
        string header = context.Request.Headers.Authorization.ToString();
        return header.StartsWith("Bearer ", StringComparison.OrdinalIgnoreCase)
            ? header["Bearer ".Length..].Trim() : header.Trim();
    }
}
