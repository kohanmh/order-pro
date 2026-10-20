namespace OrderPro.Modules.MarketingIntel.Domain.Campaigns;

public sealed record SendGate(bool Allowed, string Reason);
