using OrderPro.BuildingBlocks.Domain;

namespace OrderPro.Modules.MarketingIntel.Domain.CustomerEvents;

public sealed class CustomerEvent : AggregateRoot<Guid>
{
    private CustomerEvent()
    {
    }

    private CustomerEvent(Guid id) : base(id)
    {
    }

    public string Name { get; private set; } = string.Empty;
    public Guid? CustomerId { get; private set; }
    public Guid? UserId { get; private set; }
    public Guid? StoreId { get; private set; }
    public EventSource Source { get; private set; }
    public string IdempotencyScope { get; private set; } = "server:c-:u-";
    public string SessionKey { get; private set; } = string.Empty;
    public string PayloadJson { get; private set; } = "{}";
    public string? EventKey { get; private set; }
    public DateTime OccurredAtUtc { get; private set; }
    public DateTime CreatedAtUtc { get; private set; }

    public static CustomerEvent Track(
        string name,
        Guid? customerId,
        Guid? userId,
        string? payloadJson,
        DateTime now,
        string? eventKey = null,
        Guid? storeId = null,
        string? sessionKey = null,
        EventSource source = EventSource.Server)
    {
        Guid? customer = EmptyToNull(customerId);
        Guid? user = EmptyToNull(userId);
        return new CustomerEvent(Guid.NewGuid())
        {
            Name = Trim(name, 120),
            CustomerId = customer,
            UserId = user,
            StoreId = EmptyToNull(storeId),
            Source = source,
            IdempotencyScope = $"{source.ToString().ToLowerInvariant()}:c{customer?.ToString("D") ?? "-"}:u{user?.ToString("D") ?? "-"}",
            SessionKey = Trim(sessionKey, 40),
            PayloadJson = string.IsNullOrWhiteSpace(payloadJson) ? "{}" : payloadJson.Trim(),
            EventKey = string.IsNullOrWhiteSpace(eventKey) ? null : Trim(eventKey, 64),
            OccurredAtUtc = now,
            CreatedAtUtc = now
        };
    }

    internal static string Trim(string? value, int max)
    {
        string text = (value ?? string.Empty).Trim();
        return text.Length <= max ? text : text[..max];
    }

    internal static Guid? EmptyToNull(Guid? id) => id is null || id == Guid.Empty ? null : id;
}
