namespace OrderPro.Modules.MarketingIntel.Application.Rfm.Queries.ListRfm;

public sealed record ListedRfm(
    Guid Id,
    RfmNamedRef Customer,
    int Frequency,
    decimal Monetary,
    int RScore,
    int FScore,
    int MScore,
    string SegmentLabel,
    DateTime ComputedAtUtc);
