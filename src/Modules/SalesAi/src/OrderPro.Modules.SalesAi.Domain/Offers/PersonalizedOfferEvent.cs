namespace OrderPro.Modules.SalesAi.Domain.Offers;

public sealed class PersonalizedOfferEvent
{
    private PersonalizedOfferEvent()
    {
    }

    public Guid Id { get; private set; }
    public Guid OfferId { get; private set; }
    public Guid? ActorId { get; private set; }
    public OfferEventKind Kind { get; private set; }
    public string SnapshotJson { get; private set; } = "{}";
    public string RequestId { get; private set; } = string.Empty;
    public DateTime OccurredAtUtc { get; private set; }

    public static PersonalizedOfferEvent Record(
        Guid offerId,
        OfferEventKind kind,
        DateTime now,
        Guid? actorId = null,
        string? snapshotJson = null,
        string? requestId = null) =>
        new()
        {
            Id = Guid.NewGuid(),
            OfferId = offerId,
            ActorId = SalesAiText.EmptyToNull(actorId),
            Kind = kind,
            SnapshotJson = string.IsNullOrWhiteSpace(snapshotJson) ? "{}" : snapshotJson.Trim(),
            RequestId = SalesAiText.Trim(requestId, 64),
            OccurredAtUtc = now
        };
}
