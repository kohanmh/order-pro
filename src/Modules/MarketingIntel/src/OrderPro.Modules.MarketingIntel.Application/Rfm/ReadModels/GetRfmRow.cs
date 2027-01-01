namespace OrderPro.Modules.MarketingIntel.Application.Rfm.ReadModels;

public sealed record GetRfmRow(
    Guid Id,
    Guid CustomerId,
    Guid? UserId,
    int RecencyDays,
    int Frequency,
    decimal Monetary,
    int RScore,
    int FScore,
    int MScore,
    string SegmentLabel,
    DateTime ComputedAtUtc);
