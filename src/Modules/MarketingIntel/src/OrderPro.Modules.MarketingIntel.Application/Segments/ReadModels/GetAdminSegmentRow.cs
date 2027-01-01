namespace OrderPro.Modules.MarketingIntel.Application.Segments.ReadModels;

public sealed record GetAdminSegmentRow(
    Guid Id,
    string Name,
    string Description,
    Guid? OwnerId,
    int Version,
    string RuleJson,
    bool IsActive,
    DateTime CreatedAtUtc,
    DateTime UpdatedAtUtc);
