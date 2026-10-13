namespace OrderPro.Modules.MarketingIntel.Domain;

public sealed class CustomerEvent
{
    private CustomerEvent()
    {
    }

    public Guid Id { get; private set; }
    public string Name { get; private set; } = string.Empty;
    public Guid? CustomerId { get; private set; }
    public Guid? UserId { get; private set; }
    public string PayloadJson { get; private set; } = "{}";
    public string? EventKey { get; private set; }
    public DateTime OccurredAtUtc { get; private set; }

    public static CustomerEvent Track(
        string name,
        Guid? customerId,
        Guid? userId,
        string? payloadJson,
        DateTime now,
        string? eventKey = null) =>
        new()
        {
            Id = Guid.NewGuid(),
            Name = Trim(name, 120),
            CustomerId = EmptyToNull(customerId),
            UserId = EmptyToNull(userId),
            PayloadJson = string.IsNullOrWhiteSpace(payloadJson) ? "{}" : payloadJson.Trim(),
            EventKey = string.IsNullOrWhiteSpace(eventKey) ? null : Trim(eventKey, 64),
            OccurredAtUtc = now
        };

    internal static string Trim(string? value, int max)
    {
        string text = (value ?? string.Empty).Trim();
        return text.Length <= max ? text : text[..max];
    }

    internal static Guid? EmptyToNull(Guid? id) => id is null || id == Guid.Empty ? null : id;
}

public sealed class ConsentRecord
{
    private ConsentRecord()
    {
    }

    public Guid Id { get; private set; }
    public Guid? UserId { get; private set; }
    public string Destination { get; private set; } = string.Empty;
    public ConsentPurpose Purpose { get; private set; }
    public IntelChannel Channel { get; private set; }
    public ConsentDecision Decision { get; private set; }
    public DateTime RecordedAtUtc { get; private set; }
    public DateTime? GrantedAtUtc { get; private set; }
    public DateTime? RevokedAtUtc { get; private set; }

    public static ConsentRecord Record(
        Guid? userId,
        string? destination,
        IntelChannel channel,
        ConsentDecision decision,
        DateTime now,
        ConsentPurpose purpose = ConsentPurpose.Marketing)
    {
        var consent = new ConsentRecord
        {
            Id = Guid.NewGuid(),
            UserId = CustomerEvent.EmptyToNull(userId),
            Destination = CustomerEvent.Trim(destination, 200),
            Purpose = purpose,
            Channel = channel,
            RecordedAtUtc = now
        };
        consent.ApplyDecision(decision, now);
        return consent;
    }

    public void ApplyDecision(ConsentDecision decision, DateTime now)
    {
        Decision = decision;
        RecordedAtUtc = now;
        if (decision == ConsentDecision.Granted)
        {
            GrantedAtUtc = now;
            RevokedAtUtc = null;
        }
        else
        {
            RevokedAtUtc = now;
        }
    }
}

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

public sealed class BlacklistEntry
{
    private BlacklistEntry()
    {
    }

    public Guid Id { get; private set; }
    public Guid? UserId { get; private set; }
    public string Destination { get; private set; } = string.Empty;
    public string Reason { get; private set; } = string.Empty;
    public bool IsActive { get; private set; }
    public DateTime CreatedAtUtc { get; private set; }

    public static BlacklistEntry Create(Guid? userId, string? destination, string? reason, DateTime now) =>
        new()
        {
            Id = Guid.NewGuid(),
            UserId = CustomerEvent.EmptyToNull(userId),
            Destination = CustomerEvent.Trim(destination, 200),
            Reason = CustomerEvent.Trim(reason, 300),
            IsActive = true,
            CreatedAtUtc = now
        };

    public void Toggle() => IsActive = !IsActive;
}
