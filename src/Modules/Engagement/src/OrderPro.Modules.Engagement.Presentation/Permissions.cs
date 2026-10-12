namespace OrderPro.Modules.Engagement.Presentation;

internal static class Permissions
{
    internal const string Read = "engagement-read";
    internal const string Manage = "engagement-manage";
    internal const string Archive = "engagement-archive";
    internal const string PushSend = "engagement-push-send";
    internal const string Import = "engagement-import";
    internal const string Export = "engagement-export";

    /// <summary>Legacy discount list/read policy kept for Super User seeds and existing roles.</summary>
    internal const string GetDiscounts = "discounts-read";
}
