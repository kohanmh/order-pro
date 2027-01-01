using OrderPro.BuildingBlocks.Domain;

using OrderPro.Modules.MarketingIntel.Domain.CustomerEvents;

namespace OrderPro.Modules.MarketingIntel.Domain.Audit;

public sealed class IntelAuditLog : Entity<Guid>
{
    private IntelAuditLog()
    {
    }

    private IntelAuditLog(Guid id) : base(id)
    {
    }

    public Guid? ActorId { get; private set; }
    public string Action { get; private set; } = string.Empty;
    public string Subject { get; private set; } = string.Empty;
    public string ObjectType { get; private set; } = string.Empty;
    public string ObjectId { get; private set; } = string.Empty;
    public string DetailJson { get; private set; } = "{}";
    public DateTime OccurredAtUtc { get; private set; }

    public static IntelAuditLog Record(Guid? actorId, string action, string? subject, DateTime now) =>
        new IntelAuditLog(Guid.NewGuid())
        {
            ActorId = CustomerEvent.EmptyToNull(actorId),
            Action = CustomerEvent.Trim(action, 80),
            Subject = CustomerEvent.Trim(subject, 200),
            ObjectType = CustomerEvent.Trim(action, 64),
            ObjectId = CustomerEvent.Trim(subject, 64),
            DetailJson = "{}",
            OccurredAtUtc = now
        };
}
