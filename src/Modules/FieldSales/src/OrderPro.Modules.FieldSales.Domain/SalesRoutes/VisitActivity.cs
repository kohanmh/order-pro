using OrderPro.BuildingBlocks.Domain;

namespace OrderPro.Modules.FieldSales.Domain.SalesRoutes;

public static class VisitActivityActions
{
    public const string VisitStarted = "visit_started";
    public const string VisitCheckedIn = "visit_checked_in";
    public const string StoreEntered = "store_entered";
    public const string AssistedOrderSubmitted = "assisted_order_submitted";
    public const string VisitCompleted = "visit_completed";

    public static readonly IReadOnlySet<string> All = new HashSet<string>(StringComparer.Ordinal)
    {
        VisitStarted,
        VisitCheckedIn,
        StoreEntered,
        AssistedOrderSubmitted,
        VisitCompleted
    };
}

public sealed class VisitActivity : Entity
{
    private VisitActivity()
    {
    }

    public Guid Id { get; private set; }
    public Guid VisitId { get; private set; }
    public Guid ActorUserId { get; private set; }
    public string Action { get; private set; } = string.Empty;
    public string MetadataJson { get; private set; } = "{}";
    public DateTime OccurredAtUtc { get; private set; }

    public static Result<VisitActivity> Create(
        Guid visitId,
        Guid actorUserId,
        string action,
        string? metadataJson,
        DateTime occurredAtUtc)
    {
        string normalizedAction = (action ?? string.Empty).Trim();
        string normalizedMetadata = string.IsNullOrWhiteSpace(metadataJson) ? "{}" : metadataJson.Trim();
        if (visitId == Guid.Empty
            || actorUserId == Guid.Empty
            || !VisitActivityActions.All.Contains(normalizedAction)
            || normalizedMetadata.Length > 4000
            || occurredAtUtc == default)
        {
            return Result.Failure<VisitActivity>(SalesRouteErrors.InvalidVisitActivity);
        }

        return new VisitActivity
        {
            Id = Guid.NewGuid(),
            VisitId = visitId,
            ActorUserId = actorUserId,
            Action = normalizedAction,
            MetadataJson = normalizedMetadata,
            OccurredAtUtc = occurredAtUtc
        };
    }
}

public interface IVisitActivityRepository
{
    void Insert(VisitActivity activity);
}
