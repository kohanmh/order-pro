namespace OrderPro.Modules.Notification.Domain.Deliveries;

public enum NotificationChannel
{
    Push = 1,
    Sms = 2,
    Email = 3
}

public enum DeliveryStatus
{
    Pending = 1,
    Sending = 2,
    Sent = 3,
    Failed = 4
}

public enum SmsKind
{
    Text = 1,
    Otp = 2
}

public enum ProviderOutcome
{
    Sent = 1,
    Retry = 2,
    Failed = 3,
    Gone = 4
}

public enum NotificationPurpose
{
    Transactional = 1,
    Marketing = 2
}
