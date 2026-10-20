using OrderPro.Modules.MarketingIntel.Domain;

namespace OrderPro.Modules.MarketingIntel.Domain.KillSwitches;

public sealed class KillSwitch
{
    private KillSwitch()
    {
    }

    public Guid Id { get; private set; }
    public KillScope Scope { get; private set; }
    public bool IsBlocked { get; private set; }
    public DateTime UpdatedAtUtc { get; private set; }

    public static KillSwitch Create(KillScope scope, bool blocked, DateTime now) =>
        new()
        {
            Id = Guid.NewGuid(),
            Scope = scope,
            IsBlocked = blocked,
            UpdatedAtUtc = now
        };

    public void Set(bool blocked, DateTime now)
    {
        IsBlocked = blocked;
        UpdatedAtUtc = now;
    }

    public static bool Blocks(IntelChannel channel, IEnumerable<KillSwitch> switches)
    {
        KillScope channelScope = channel switch
        {
            IntelChannel.Sms => KillScope.Sms,
            IntelChannel.Email => KillScope.Email,
            _ => KillScope.Push
        };
        foreach (KillSwitch item in switches)
        {
            if (!item.IsBlocked)
            {
                continue;
            }

            if (item.Scope == KillScope.All || item.Scope == channelScope)
            {
                return true;
            }
        }

        return false;
    }
}
