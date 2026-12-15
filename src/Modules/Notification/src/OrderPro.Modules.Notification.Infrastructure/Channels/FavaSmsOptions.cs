namespace OrderPro.Modules.Notification.Infrastructure.Channels;

internal sealed class FavaSmsOptions
{
    public const string SectionName = "Notification:Fava";

    public string ApiKey { get; set; } = string.Empty;
    public string SendUrl { get; set; } = string.Empty;
    public string SourceNumber { get; set; } = string.Empty;
    public string OtpMessageTemplate { get; set; } = "سیمُرغ\nکد تأیید شما: {code}\nاین کد را در اختیار دیگران قرار ندهید.";
}
