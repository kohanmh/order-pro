namespace OrderPro.Modules.Engagement.Infrastructure.Notifications;

internal sealed class NotificationClientOptions
{
    public const string SectionName = "Engagement:Notification";

    public string BaseUrl { get; init; } = string.Empty;
}
