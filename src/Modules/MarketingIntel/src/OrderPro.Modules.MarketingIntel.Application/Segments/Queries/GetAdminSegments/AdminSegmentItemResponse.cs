namespace OrderPro.Modules.MarketingIntel.Application.Segments.Queries.GetAdminSegments;

public sealed record NamedRef(Guid Id, string Name);

public sealed record AdminSegmentItemResponse(
    Guid Id,
    string Name,
    NamedRef? Owner,
    int Version,
    bool IsActive,
    DateTime CreatedAtUtc);
