namespace OrderPro.Modules.Notification.Domain.Deliveries;

public enum ProviderOutcome
{
    Sent = 1,
    Retry = 2,
    Failed = 3,
    Gone = 4
}
