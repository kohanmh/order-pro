using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.Modules.MarketingIntel.Application.Segments.Queries.GetAdminSegments;

namespace OrderPro.Modules.MarketingIntel.Application.Segments.Queries.GetAdminSegment;

public sealed record GetAdminSegmentQuery(Guid Id) : IQuery<AdminSegmentResponse>;

public sealed record AdminSegmentResponse(
    Guid Id,
    string Name,
    string Description,
    NamedRef? Owner,
    int Version,
    string QueryDefinition,
    bool IsActive,
    DateTime CreatedAtUtc,
    DateTime UpdatedAtUtc);
