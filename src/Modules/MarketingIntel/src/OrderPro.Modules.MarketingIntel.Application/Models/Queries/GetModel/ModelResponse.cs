namespace OrderPro.Modules.MarketingIntel.Application.Models.Queries.GetModel;

public sealed record ModelResponse(
    Guid Id,
    string Name,
    string Version,
    string Status,
    string MetricsJson,
    string FeatureSchemaJson,
    ModelNamedRef? Owner,
    string Notes,
    DateTime CreatedAtUtc);
