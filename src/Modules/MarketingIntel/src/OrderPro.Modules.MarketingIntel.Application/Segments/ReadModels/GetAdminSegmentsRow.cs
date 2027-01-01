namespace OrderPro.Modules.MarketingIntel.Application.Segments.ReadModels;

public sealed record GetAdminSegmentsRow(
    Guid Id,
    string Name,
    Guid? OwnerId,
    int Version,
    bool IsActive,
    DateTime CreatedAtUtc);
