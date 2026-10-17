namespace OrderPro.Modules.Engagement.Application.Notifications.Queries.GetNotification;

public sealed record NotificationInboxResponse(
    Guid Id,
    string Title,
    string Body,
    string TargetPath,
    string? MediaObjectKey,
    string MediaKind,
    string? PosterObjectKey,
    DateTime CreatedAtUtc);
