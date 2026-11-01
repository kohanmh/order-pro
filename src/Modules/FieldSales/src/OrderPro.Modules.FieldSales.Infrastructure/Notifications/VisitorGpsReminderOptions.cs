namespace OrderPro.Modules.FieldSales.Infrastructure.Notifications;

internal sealed class VisitorGpsReminderOptions
{
    public const string SectionName = "FieldSales:GpsReminder";

    public bool Enabled { get; init; } = true;
    public string StartLocalTime { get; init; } = "07:00";
    public string EndLocalTime { get; init; } = "21:00";
    public int ReminderIntervalMinutes { get; init; } = 30;
    public int LocationStaleAfterMinutes { get; init; } = 10;
    public int SchedulerIntervalSeconds { get; init; } = 60;
    public string Title { get; init; } = "موقعیت مکانی خاموش است";
    public string Body { get; init; } = "تا پایان تور امروز ویزیت انجام\u200Cنشده دارید. لطفاً GPS را فعال کنید.";
    public string ClickPath { get; init; } = "/visitor";
}

internal sealed class FieldSalesNotificationOptions
{
    public const string SectionName = "FieldSales:Notification";

    public string BaseUrl { get; init; } = string.Empty;
    public string InternalApiKey { get; init; } = string.Empty;
}
