using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.MarketingIntel.Domain;
using OrderPro.Modules.MarketingIntel.Domain.CustomerEvents;

namespace OrderPro.Modules.MarketingIntel.Domain.Consents;

public sealed class ConsentRecord : AggregateRoot<Guid>
{
    private ConsentRecord()
    {
    }

    private ConsentRecord(Guid id) : base(id)
    {
    }

    public Guid? UserId { get; private set; }
    public Guid? CustomerId { get; private set; }
    public string Destination { get; private set; } = string.Empty;
    public ConsentPurpose Purpose { get; private set; }
    public IntelChannel Channel { get; private set; }
    public ConsentDecision Decision { get; private set; }
    public string Source { get; private set; } = string.Empty;
    public string Notes { get; private set; } = string.Empty;
    public DateTime RecordedAtUtc { get; private set; }
    public DateTime? GrantedAtUtc { get; private set; }
    public DateTime? RevokedAtUtc { get; private set; }

    public static ConsentRecord Record(
        Guid? userId,
        string? destination,
        IntelChannel channel,
        ConsentDecision decision,
        DateTime now,
        ConsentPurpose purpose = ConsentPurpose.Marketing,
        Guid? customerId = null,
        string? source = null,
        string? notes = null)
    {
        var consent = new ConsentRecord(Guid.NewGuid())
        {
            UserId = CustomerEvent.EmptyToNull(userId),
            CustomerId = CustomerEvent.EmptyToNull(customerId),
            Destination = CustomerEvent.Trim(destination, 200),
            Purpose = purpose,
            Channel = channel,
            Source = CustomerEvent.Trim(source, 64),
            Notes = CustomerEvent.Trim(notes, 255),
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
        else if (decision == ConsentDecision.Denied)
        {
            RevokedAtUtc = now;
        }
    }

    public void SetCustomer(Guid? customerId)
    {
        CustomerId = CustomerEvent.EmptyToNull(customerId);
    }

    public void SetSource(string? source)
    {
        Source = CustomerEvent.Trim(source, 64);
    }

    public void SetNotes(string? notes)
    {
        Notes = CustomerEvent.Trim(notes, 255);
    }

    public Result Update(
        Guid? userId,
        Guid? customerId,
        string? destination,
        IntelChannel channel,
        ConsentDecision decision,
        ConsentPurpose purpose,
        string? source,
        string? notes,
        DateTime now)
    {
        if (userId is null && string.IsNullOrWhiteSpace(destination))
        {
            return Result.Failure(MarketingIntelErrors.Invalid);
        }

        UserId = CustomerEvent.EmptyToNull(userId);
        SetCustomer(customerId);
        Destination = CustomerEvent.Trim(destination, 200);
        Purpose = purpose;
        Channel = channel;
        SetSource(source);
        SetNotes(notes);
        ApplyDecision(decision, now);
        return Result.Success();
    }
}
