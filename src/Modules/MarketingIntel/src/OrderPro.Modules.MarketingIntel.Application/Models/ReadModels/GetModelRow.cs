namespace OrderPro.Modules.MarketingIntel.Application.Models.ReadModels;

public sealed record GetModelRow(
    Guid Id,
    string Name,
    string Version,
    string Status,
    string MetricsJson,
    string FeatureSchemaJson,
    Guid? OwnerId,
    string Notes,
    DateTime CreatedAtUtc);
