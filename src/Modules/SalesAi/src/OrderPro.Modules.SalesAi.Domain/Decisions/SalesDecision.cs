using OrderPro.BuildingBlocks.Domain;

namespace OrderPro.Modules.SalesAi.Domain.Decisions;

public sealed class SalesDecision : Entity<Guid>
{
    private SalesDecision() { }

    private SalesDecision(Guid id) : base(id)
    {
    }

    public SalesDecisionKind Kind { get; private set; }
    public Guid? CustomerId { get; private set; }
    public Guid? ProductId { get; private set; }
    public SalesDecisionOutcome Outcome { get; private set; }
    public string Reason { get; private set; } = string.Empty;
    public DateTime OccurredAtUtc { get; private set; }

    public static SalesDecision Record(
        SalesDecisionKind kind,
        Guid? customerId,
        Guid? productId,
        SalesDecisionOutcome outcome,
        string reason,
        DateTime now) =>
        new(Guid.NewGuid())
        {
            Kind = kind,
            CustomerId = customerId is null || customerId == Guid.Empty ? null : customerId,
            ProductId = productId is null || productId == Guid.Empty ? null : productId,
            Outcome = outcome,
            Reason = string.IsNullOrWhiteSpace(reason) ? string.Empty : reason.Trim(),
            OccurredAtUtc = now
        };
}
