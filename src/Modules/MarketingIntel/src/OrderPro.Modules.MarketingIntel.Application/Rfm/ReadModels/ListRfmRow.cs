namespace OrderPro.Modules.MarketingIntel.Application.Rfm.ReadModels;

public sealed record ListRfmRow(
    Guid Id,
    Guid CustomerId,
    int Frequency,
    decimal Monetary,
    int RScore,
    int FScore,
    int MScore,
    string SegmentLabel,
    DateTime ComputedAtUtc);
