using OrderPro.Modules.MarketingIntel.Application.Rfm.Queries.ListRfm;

namespace OrderPro.Modules.MarketingIntel.Application.Rfm.Queries.GetRfm;

public sealed record RfmResponse(
    Guid Id,
    RfmNamedRef Customer,
    RfmNamedRef? User,
    int RecencyDays,
    int Frequency,
    decimal Monetary,
    int RScore,
    int FScore,
    int MScore,
    string SegmentLabel,
    DateTime ComputedAtUtc);
