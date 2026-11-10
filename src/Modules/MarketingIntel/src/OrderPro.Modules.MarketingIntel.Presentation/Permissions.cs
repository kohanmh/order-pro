namespace OrderPro.Modules.MarketingIntel.Presentation;

internal static class Permissions
{
    internal const string View = "marketing-intel-read";
    internal const string ManageCampaigns = "marketing-intel-campaigns-manage";
    internal const string ApproveCampaigns = "marketing-intel-campaigns-approve";
    internal const string RunSegments = "marketing-intel-segments-run";
    internal const string ExportAudience = "marketing-intel-segments-export";
    internal const string ManageWebhooks = "marketing-intel-webhooks-manage";
    internal const string ManageKillSwitch = "marketing-intel-kill-switch";

    /// <summary>Customer app: marketing consents.</summary>
    internal const string CustomerConsentsWrite = "customer-consents:write";
}
