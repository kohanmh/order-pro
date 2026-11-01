using System.Security.Claims;
using Microsoft.AspNetCore.Http;
using OrderPro.BuildingBlocks.Application.Authentication;

namespace OrderPro.Modules.Ordering.Presentation;

internal static class CurrentUser
{
    public static bool TryGetId(ClaimsPrincipal claims, out Guid userId)
    {
        string? raw = claims.FindFirst(ClaimTypes.NameIdentifier)?.Value ?? claims.FindFirst("sub")?.Value;
        return Guid.TryParse(raw, out userId) && userId != Guid.Empty;
    }

    public static bool TryGetTrustedId(ClaimsPrincipal claims, out Guid userId)
    {
        if (VisitorStoreSessionContract.TryRead(claims, out VisitorStoreSession session))
        {
            userId = session.ActorId;
            return true;
        }

        string[] values = claims.FindAll("sub").Select(x => x.Value).ToArray();
        if (values.Length != 1 || !Guid.TryParse(values[0], out userId) || userId == Guid.Empty)
        {
            userId = Guid.Empty;
            return false;
        }

        return true;
    }

    public static bool TryGetBearer(HttpRequest request, out string token)
    {
        string value = request.Headers.Authorization.ToString();
        const string prefix = "Bearer ";
        if (!value.StartsWith(prefix, StringComparison.OrdinalIgnoreCase) || value.Length <= prefix.Length)
        {
            token = string.Empty;
            return false;
        }

        token = value[prefix.Length..].Trim();
        return token.Length > 0;
    }

    public static (Guid? CustomerId, Guid? StoreId, bool FilterByCreator) GetOrderScope(
        ClaimsPrincipal claims,
        Guid? customerId,
        Guid? storeId)
    {
        if (!VisitorStoreSessionContract.TryRead(claims, out VisitorStoreSession session))
        {
            return (customerId, storeId, false);
        }

        return (session.CustomerId, session.StoreId, true);
    }

    public static bool IsOrderingAdmin(ClaimsPrincipal claims) =>
        claims.HasClaim("permission", Permissions.GetOrders)
        || claims.HasClaim("permission", Permissions.ManageRoutes)
        || claims.HasClaim("permission", Permissions.ManageOrdering)
        || claims.IsInRole("ordering-admin")
        || claims.IsInRole("Super User");
}
