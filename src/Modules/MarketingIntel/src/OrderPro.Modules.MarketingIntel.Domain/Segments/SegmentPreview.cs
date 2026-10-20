namespace OrderPro.Modules.MarketingIntel.Domain.Segments;

public sealed record SegmentPreview(
    int Count,
    IReadOnlyList<Guid> SampleUserIds,
    IReadOnlyList<string> ExclusionNotes,
    IReadOnlyList<Guid> UserIds);
