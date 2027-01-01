using OrderPro.BuildingBlocks.Domain;

using OrderPro.Modules.MarketingIntel.Domain.CustomerEvents;

namespace OrderPro.Modules.MarketingIntel.Domain.Blacklist;

public sealed class BlacklistEntry : AggregateRoot<Guid>
{
    private BlacklistEntry()
    {
    }

    private BlacklistEntry(Guid id) : base(id)
    {
    }

    public Guid? UserId { get; private set; }
    public string Destination { get; private set; } = string.Empty;
    public string Reason { get; private set; } = string.Empty;
    public bool IsActive { get; private set; }
    public DateTime CreatedAtUtc { get; private set; }

    public static BlacklistEntry Create(Guid? userId, string? destination, string? reason, DateTime now) =>
        new BlacklistEntry(Guid.NewGuid())
        {
            UserId = CustomerEvent.EmptyToNull(userId),
            Destination = CustomerEvent.Trim(destination, 200),
            Reason = CustomerEvent.Trim(reason, 300),
            IsActive = true,
            CreatedAtUtc = now
        };

    public void Toggle() => IsActive = !IsActive;
}
