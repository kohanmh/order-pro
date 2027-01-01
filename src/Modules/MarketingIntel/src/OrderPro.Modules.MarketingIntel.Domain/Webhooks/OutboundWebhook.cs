using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.MarketingIntel.Domain;

namespace OrderPro.Modules.MarketingIntel.Domain.Webhooks;

public sealed class OutboundWebhook : AggregateRoot<Guid>
{
    private OutboundWebhook()
    {
    }

    private OutboundWebhook(Guid id) : base(id)
    {
    }

    public string Name { get; private set; } = string.Empty;
    public string Url { get; private set; } = string.Empty;
    public string Secret { get; private set; } = string.Empty;
    public bool IsActive { get; private set; }
    public string EventsJson { get; private set; } = "[]";
    public DateTime CreatedAtUtc { get; private set; }

    public static Result<OutboundWebhook> Create(string name, string destination, string secret, string? eventsJson, DateTime now)
    {
        string normalized = (name ?? string.Empty).Trim();
        if (normalized.Length is 0 or > 120 || !WebhookUrl.IsPublicHttps(destination) || string.IsNullOrWhiteSpace(secret))
        {
            return Result.Failure<OutboundWebhook>(MarketingIntelErrors.Invalid);
        }

        return new OutboundWebhook(Guid.NewGuid())
        {
            Name = normalized,
            Url = destination.Trim(),
            Secret = secret.Trim(),
            IsActive = true,
            EventsJson = string.IsNullOrWhiteSpace(eventsJson) ? "[]" : eventsJson.Trim(),
            CreatedAtUtc = now
        };
    }

    public void Toggle() => IsActive = !IsActive;
}
