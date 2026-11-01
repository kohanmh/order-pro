using System.Security.Claims;

namespace OrderPro.BuildingBlocks.Application.Authentication;

public sealed record VisitorStoreSession(
    Guid SubjectId,
    Guid ActorId,
    Guid VisitId,
    Guid CustomerId,
    Guid StoreId);

public static class VisitorStoreSessionContract
{
    public const string HeaderName = "X-OrderPro-Visitor-Session";
    public const string CachePrefix = "fieldsales:store-session:";
    public const string ActorClaim = "orderpro_visitor_actor";
    public const string VisitClaim = "orderpro_visitor_visit";
    public const string CustomerClaim = "orderpro_visitor_customer";
    public const string StoreClaim = "orderpro_visitor_store";

    public static string CacheKey(string handle) => $"{CachePrefix}{handle}";

    public static bool TryRead(ClaimsPrincipal principal, out VisitorStoreSession session)
    {
        session = null!;
        string? subject = principal.FindFirst("sub")?.Value
            ?? principal.FindFirst(ClaimTypes.NameIdentifier)?.Value;
        Guid subjectId = Guid.Empty;
        Guid actorId = Guid.Empty;
        Guid visitId = Guid.Empty;
        Guid customerId = Guid.Empty;
        Guid storeId = Guid.Empty;
        bool valid = Guid.TryParse(subject, out subjectId)
            && Guid.TryParse(principal.FindFirst(ActorClaim)?.Value, out actorId)
            && Guid.TryParse(principal.FindFirst(VisitClaim)?.Value, out visitId)
            && Guid.TryParse(principal.FindFirst(CustomerClaim)?.Value, out customerId)
            && Guid.TryParse(principal.FindFirst(StoreClaim)?.Value, out storeId);
        if (!valid)
        {
            return false;
        }

        session = new VisitorStoreSession(subjectId, actorId, visitId, customerId, storeId);
        return true;
    }
}
