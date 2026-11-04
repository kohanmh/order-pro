namespace OrderPro.Modules.MarketingIntel.Application.Dashboard.Queries.IntelDashboards;

public sealed record IntelDashboard(
    int Campaigns,
    int Segments,
    int Journeys,
    int Experiments,
    int Blacklist,
    int Events);
