namespace OrderPro.Modules.Notification.Application.Abstractions.Security;

public sealed class NotificationInternalOptions
{
    public const string SectionName = "Notification";

    public string InternalApiKey { get; init; } = string.Empty;
}
