using System.Security.Claims;
using OrderPro.BuildingBlocks.Application.Authentication;
using OrderPro.BuildingBlocks.Application.Caching;
using MediatR;
using Microsoft.Extensions.Primitives;
using OrderPro.Modules.FieldSales.Application.Visits.Queries.GetVisitorVisit;
using OrderPro.Modules.FieldSales.Application.Visits.Queries.GetVisitorVisits;
using OrderPro.BuildingBlocks.Domain;

namespace OrderPro.Api.Middleware;

internal sealed class VisitorStoreSessionMiddleware(RequestDelegate next)
{
    public async Task InvokeAsync(HttpContext context, ICacheService cache, ISender sender)
    {
        string handle = context.Request.Headers[VisitorStoreSessionContract.HeaderName].ToString().Trim();
        if (handle.Length == 0)
        {
            await next(context);
            return;
        }

        if (handle.Length != 64 || handle.Any(character => !Uri.IsHexDigit(character)))
        {
            await Reject(context);
            return;
        }

        VisitorStoreSession? session = await cache.GetAsync<VisitorStoreSession>(
            VisitorStoreSessionContract.CacheKey(handle), context.RequestAborted);
        string? rawSubject = context.User.FindFirst("sub")?.Value
            ?? context.User.FindFirst(ClaimTypes.NameIdentifier)?.Value;
        if (session is null || !Guid.TryParse(rawSubject, out Guid subjectId) || subjectId != session.SubjectId)
        {
            await Reject(context);
            return;
        }

        if (!ScopeMatches(context.Request, session) || IsCustomerAccountPath(context.Request.Path))
        {
            await Reject(context);
            return;
        }

        Result<RouteVisitResponse> visit = await sender.Send(
            new GetVisitorVisitQuery(session.SubjectId, session.VisitId), context.RequestAborted);
        if (visit.IsFailure
            || visit.Value.CustomerId != session.CustomerId
            || visit.Value.StoreId != session.StoreId
            || visit.Value.Status is "done" or "skipped")
        {
            await cache.RemoveAsync(VisitorStoreSessionContract.CacheKey(handle), context.RequestAborted);
            await Reject(context);
            return;
        }

        if (context.User.Identity is ClaimsIdentity identity)
        {
            identity.AddClaim(new Claim(VisitorStoreSessionContract.ActorClaim, session.ActorId.ToString("D")));
            identity.AddClaim(new Claim(VisitorStoreSessionContract.VisitClaim, session.VisitId.ToString("D")));
            identity.AddClaim(new Claim(VisitorStoreSessionContract.CustomerClaim, session.CustomerId.ToString("D")));
            identity.AddClaim(new Claim(VisitorStoreSessionContract.StoreClaim, session.StoreId.ToString("D")));
        }

        await cache.SetAsync(
            VisitorStoreSessionContract.CacheKey(handle),
            session,
            TimeSpan.FromMinutes(15),
            context.RequestAborted);

        await next(context);
    }

    private static bool ScopeMatches(HttpRequest request, VisitorStoreSession session) =>
        QueryMatches(request, "customerId", session.CustomerId)
        && QueryMatches(request, "storeId", session.StoreId);

    private static bool QueryMatches(HttpRequest request, string name, Guid expected) =>
        !request.Query.TryGetValue(name, out StringValues values)
        || values.Count == 1 && Guid.TryParse(values[0], out Guid value) && value == expected;

    private static bool IsCustomerAccountPath(PathString path)
    {
        string value = path.Value ?? string.Empty;
        string normalized = value.TrimEnd('/');
        return normalized.EndsWith("/me/customers", StringComparison.OrdinalIgnoreCase)
            || value.Contains("/mobile/devices", StringComparison.OrdinalIgnoreCase)
            || value.Contains("/mobile/portal/wallet", StringComparison.OrdinalIgnoreCase)
            || value.Contains("/mobile/portal/credit", StringComparison.OrdinalIgnoreCase)
            || value.Contains("/mobile/portal/consents", StringComparison.OrdinalIgnoreCase);
    }

    private static Task Reject(HttpContext context)
    {
        context.Response.StatusCode = StatusCodes.Status403Forbidden;
        return context.Response.WriteAsJsonAsync(new
        {
            title = "VisitorStoreSession.Forbidden",
            detail = "The selected visit does not grant access to this customer or store."
        }, context.RequestAborted);
    }
}
