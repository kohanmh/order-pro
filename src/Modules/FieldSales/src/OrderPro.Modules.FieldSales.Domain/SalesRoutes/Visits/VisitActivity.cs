using OrderPro.BuildingBlocks.Domain;

namespace OrderPro.Modules.FieldSales.Domain.SalesRoutes;

public sealed class VisitActivity : Entity<Guid>
{
    private VisitActivity()
    {
    }

    private VisitActivity(
        Guid id,
        Guid visitId,
        Guid actorUserId,
        string action,
        string metadataJson,
        DateTime occurredAtUtc)
        : base(id)
    {
        VisitId = visitId;
        ActorUserId = actorUserId;
        Action = action;
        MetadataJson = metadataJson;
        OccurredAtUtc = occurredAtUtc;
    }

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

        return new VisitActivity(
            Guid.NewGuid(),
            visitId,
            actorUserId,
            normalizedAction,
            normalizedMetadata,
            occurredAtUtc);
    }
}
